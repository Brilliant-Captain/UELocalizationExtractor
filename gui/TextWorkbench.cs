using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AssetParser;
using UE4localizationsTool.Core.Hash;

namespace ExtractorGui;
internal record TextQuery(string Search = "", string Column = "all", string Namespace = "", bool Regex = false,
    bool CaseSensitive = false, bool Invert = false, bool Changed = false, string Sort = "id", int Page = 0, int PageSize = 150);
internal sealed partial class TextWorkbench {
    internal string Input { get; private set; } = "";
    internal string Output { get; private set; } = "";
    internal List<TextEntry> Entries { get; private set; } = [];
    internal bool IsLocres => _locres != null;
    internal bool CanSave { get; private set; } = true;
    internal bool Dirty { get; private set; }
    private LocresDocument? _locres;
    private readonly Dictionary<string, string> _fingerprints = new(StringComparer.OrdinalIgnoreCase);
    private sealed record RevisionState(List<TextEntry> Rows, HashSet<int> DifferenceIds, string DifferenceSource);
    private readonly List<RevisionState> _undo = [], _redo = [];
    private HashSet<int> _differenceIds = [];
    private string _differenceSource = "";
    internal long Revision { get; private set; }
    private RevisionState Snapshot()=>new(Entries,_differenceIds,_differenceSource);
    private List<TextEntry> _saved = [];
    private static string Hash(string path) { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)); }
    internal static TextWorkbench Open(string path) {
        path = Path.GetFullPath(path); string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is not (".locres" or ".uasset" or ".umap")) throw new IOException("Choose a locres, uasset or umap file.");
        if (new FileInfo(path).Length > 256L * 1024 * 1024) throw new IOException("File exceeds 256 MiB.");
        var doc = new TextWorkbench { Input = path };
        foreach (string candidate in new[] { path, Path.ChangeExtension(path, ".uexp"), Path.ChangeExtension(path, ".ubulk"), Path.ChangeExtension(path, ".uptnl") }.Distinct())
            if (File.Exists(candidate)) doc._fingerprints[candidate] = Hash(candidate);
        if (ext == ".locres") { doc._locres = LocresDocument.Read(path); doc.Entries = doc._locres.Entries; }
        else {
            var asset = new Uexp(Uexp.GetUasset(path)); doc.CanSave = asset.IsGood;
            if (asset.Strings.Count > 1_000_000) throw new IOException("Too many text entries.");
            doc.Entries = asset.Strings.Select((r, i) => new TextEntry(i, "", r[0], r[1], r[1], Editable: r.Count < 4 || r[3] != "#FF0000")).ToList();
        }
        doc._saved = [.. doc.Entries]; return doc;
    }
    internal IEnumerable<TextEntry> Filter(TextQuery query) {
        Regex? regex = query.Regex && query.Search.Length > 0 ? new Regex(query.Search,
            query.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)) : null;
        if (query.Search.Length > 1000) throw new IOException("Search exceeds 1000 characters.");
        bool Matches(TextEntry e) {
            if (query.Namespace.Length > 0 && e.Namespace != query.Namespace) return false;
            if (query.Changed && e.Mark.Length == 0) return false;
            string value = query.Column switch { "key" => e.Key, "text" => e.Text, _ => e.Namespace + "\n" + e.Key + "\n" + e.Text };
            bool match = regex?.IsMatch(value) ?? value.Contains(query.Search, query.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            return query.Invert ? !match : match;
        }
        var filtered = Entries.Where(Matches);
        return query.Sort switch { "key" => filtered.OrderBy(e => e.Key, StringComparer.Ordinal), "text" => filtered.OrderBy(e => e.Text, StringComparer.Ordinal), _ => filtered };
    }
    internal object View(TextQuery query) {
        var filtered = Filter(query).ToList(); int pageSize = Math.Clamp(query.PageSize, 1, 5000);
        int page = Math.Clamp(query.Page, 0, Math.Max(0, (filtered.Count - 1) / pageSize));
        return new { input = Input, output = Output, kind = IsLocres ? "locres" : "asset", version = _locres?.Version,
            revision = Revision, differenceCount = _differenceIds.Count, differenceSource = _differenceSource,
            dirty = Dirty, canSave = CanSave, undo = _undo.Count > 0, redo = _redo.Count > 0,
            total = Entries.Count, changed = Entries.Count(e => e.Mark.Length > 0), matched = filtered.Count, page, pageSize,
            namespaces = Entries.Select(e => e.Namespace).Distinct().Order().ToArray(), rows = filtered.Skip(page * pageSize).Take(pageSize).ToArray() };
    }
    private void Commit(List<TextEntry> next, HashSet<int>? differences = null, string? source = null) {
        Validate(next);
        if (Entries.SequenceEqual(next)) return;
        _undo.Add(Snapshot()); if (_undo.Count > 20) _undo.RemoveAt(0); _redo.Clear();
        var live=next.Select(e=>e.Id).ToHashSet();
        _differenceIds=new HashSet<int>((differences??_differenceIds).Where(live.Contains));
        if(source!=null)_differenceSource=source;
        Entries=next;Revision++;
        Dirty = !Entries.SequenceEqual(_saved); Output = "";
    }
    private void Validate(List<TextEntry> rows) {
        if (rows.Count > 1_000_000) throw new IOException("Too many entries.");
        if (rows.Any(e => e.Text.Length > 2_000_000 || e.Key.Length > 100_000 || e.Namespace.Length > 100_000 || e.Text.Contains('\0') || e.Key.Contains('\0') || e.Namespace.Contains('\0')))
            throw new IOException("Invalid text length or embedded NUL.");
        if (IsLocres && rows.Select(e => (e.Namespace, e.Key)).Distinct().Count() != rows.Count) throw new IOException("Duplicate namespace/key.");
    }
    internal void Edit(TextEntry edited) {
        var old = Entries.Single(e => e.Id == edited.Id);
        if (!old.Editable) throw new IOException("This asset field is read-only.");
        string ns = IsLocres ? edited.Namespace : old.Namespace, key = IsLocres ? edited.Key : old.Key;
        uint nh = ns == old.Namespace ? old.NamespaceHash : Entries.FirstOrDefault(e => e.Namespace == ns)?.NamespaceHash ?? _locres!.IdentityHash(ns);
        uint kh = key == old.Key ? old.KeyHash : _locres!.IdentityHash(key);
        var next = Entries.Select(e => e.Id == edited.Id ? e with { Namespace = ns, Key = key, NamespaceHash = nh, KeyHash = kh, Text = edited.Text, Mark = "text" } : e).ToList();
        Commit(next);
    }
    internal void Add(string ns, string key, string text) {
        RequireLocres(); if (key.Length == 0) throw new IOException("Key is required.");
        int id = Entries.Count == 0 ? 0 : Entries.Max(e => e.Id) + 1;
        uint nh = Entries.FirstOrDefault(e => e.Namespace == ns)?.NamespaceHash ?? _locres!.IdentityHash(ns);
        Commit([.. Entries, new(id, ns, key, text, text, nh, _locres!.IdentityHash(key), text.StrCrc32(), Mark: "added")]);
    }
    internal void Delete(HashSet<int> ids) { RequireLocres(); Commit(Entries.Where(e => !ids.Contains(e.Id)).ToList()); }
    internal void Undo(bool redo = false) {
        var from = redo ? _redo : _undo; var to = redo ? _undo : _redo;
        if (from.Count == 0) return;
        to.Add(Snapshot()); var state=from[^1]; Entries=state.Rows; _differenceIds=state.DifferenceIds; _differenceSource=state.DifferenceSource; from.RemoveAt(from.Count - 1); Revision++; Dirty = !Entries.SequenceEqual(_saved); Output = "";
    }
    internal int Replace(TextQuery query, string find, string replacement, bool apply) {
        if (find.Length == 0 || find.Length > 1000) throw new IOException("Enter replacement search text (1–1000 characters).");
        var ids = Filter(query).Where(e => e.Editable).Select(e => e.Id).ToHashSet();
        var rx = new Regex(query.Regex ? find : Regex.Escape(find), query.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        var next = Entries.Select(e => !ids.Contains(e.Id) ? e : e with { Text = query.Regex ? rx.Replace(e.Text, replacement) : rx.Replace(e.Text, _ => replacement) }).ToList();
        int count = next.Where((e, i) => e.Text != Entries[i].Text).Count();
        if (apply) Commit(next.Select((e, i) => e.Text != Entries[i].Text ? e with { Mark = "text" } : e).ToList());
        return count;
    }
    private void RequireLocres() { if (!IsLocres) throw new IOException("This operation requires a locres document."); }
    internal TextChangePlan PlanMerge(string path, string mode, bool keepDifferences=false, string hashPolicy="all") {
        RequireLocres();
        if (mode is not ("append" or "text" or "textAndHash" or "translation" or "hashSame" or "hashDifferent" or "hashAll")) throw new IOException("Unknown merge mode.");
        if(hashPolicy is not ("all" or "source"))throw new IOException("Invalid hash matching policy.");
        bool textMode=mode is "text" or "textAndHash" or "translation";
        if(keepDifferences&&!textMode)throw new IOException("Difference cleanup requires a text overwrite operation.");
        var differenceIds=new HashSet<int>();int matched=0,hashSkipped=0;
        var other = LocresDocument.Read(path); var old = other.Entries.ToDictionary(e => (e.Namespace, e.Key));
        var existing = Entries.Select(e => (e.Namespace, e.Key)).ToHashSet(); var next = new List<TextEntry>();
        var namespaceUpdates = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (var e in Entries) {
            var updated = e;
            if (old.TryGetValue((e.Namespace, e.Key), out var found)) {
                matched++;
                bool same = e.Text == found.Text;
                bool hashesMatch=e.SourceHash==found.SourceHash&&(hashPolicy=="source"||e.NamespaceHash==found.NamespaceHash&&e.KeyHash==found.KeyHash);
                if(mode=="translation"&&!hashesMatch)hashSkipped++;
                if(textMode&&!same&&(mode!="translation"||hashesMatch)) {
                    updated=e with{Text=found.Text,SourceHash=mode=="textAndHash"?found.SourceHash:e.SourceHash,Mark="text"};
                    differenceIds.Add(e.Id);
                }
                if (mode == "hashAll" || mode == "hashSame" && same || mode == "hashDifferent" && !same) {
                    uint nh = _locres!.Version == other.Version ? found.NamespaceHash : _locres.IdentityHash(e.Namespace);
                    uint kh = _locres.Version == other.Version ? found.KeyHash : _locres.IdentityHash(e.Key);
                    namespaceUpdates[e.Namespace] = nh;
                    if (kh != e.KeyHash || found.SourceHash != e.SourceHash) updated = e with { KeyHash = kh, SourceHash = found.SourceHash, Mark = "hash" };
                }
            }
            next.Add(updated);
        }
        if (mode == "append") {
            int id = Entries.Count == 0 ? 0 : Entries.Max(e => e.Id) + 1;
            var namespaces = Entries.GroupBy(e => e.Namespace).ToDictionary(g => g.Key, g => g.First().NamespaceHash);
            foreach (var e in other.Entries.Where(e => !existing.Contains((e.Namespace, e.Key)))) {
                uint nh = namespaces.TryGetValue(e.Namespace, out var known) ? known : _locres!.Version == other.Version ? e.NamespaceHash : _locres.IdentityHash(e.Namespace);
                next.Add(e with { Id = id++, NamespaceHash = nh, KeyHash = _locres!.Version == other.Version ? e.KeyHash : _locres.IdentityHash(e.Key), Mark = "added" });
            }
        }
        next = next.Select(e => namespaceUpdates.TryGetValue(e.Namespace, out uint h) && h != e.NamespaceHash ? e with { NamespaceHash = h, Mark = "hash" } : e).ToList();
        int changed = next.Where((e, i) => i >= Entries.Count || e != Entries[i]).Count();
        int removed=0;
        if(keepDifferences&&differenceIds.Count>0){removed=next.Count-differenceIds.Count;next=next.Where(e=>differenceIds.Contains(e.Id)).ToList();}
        return new(this,Revision,next,changed,removed,matched,hashSkipped,textMode&&differenceIds.Count>0?differenceIds:null,path,mode);
    }
    internal int Merge(string path,string mode,bool apply,bool keepDifferences=false,string hashPolicy="all") {
        var plan=PlanMerge(path,mode,keepDifferences,hashPolicy);if(apply)ApplyPlan(plan);return plan.Changed;

    }
    internal void Rehash(bool source) {
        RequireLocres();
        Commit(Entries.Select(e => e with { NamespaceHash = _locres!.IdentityHash(e.Namespace), KeyHash = _locres.IdentityHash(e.Key),
            SourceHash = source ? e.Text.StrCrc32() : e.SourceHash, Mark = "hash" }).ToList());
    }
    internal void SetHashes(int id, uint nh, uint kh, uint sh) {
        RequireLocres(); var row = Entries.Single(e => e.Id == id);
        Commit(Entries.Select(e => e.Namespace != row.Namespace ? e : e.Id == id ? e with { NamespaceHash = nh, KeyHash = kh, SourceHash = sh, Mark = "hash" } : e with { NamespaceHash = nh, Mark = "hash" }).ToList());
    }
    internal static string ExportExtension(string format) => format switch {
        "csv" => ".csv", "txt" or "txtNames" => ".txt", "json" => ".json",
        _ => throw new IOException("Unknown text export format.")
    };
    internal void Export(string path, string format) {
        string ext = ExportExtension(format); path = Path.GetFullPath(path);
        if (!Path.GetExtension(path).Equals(ext, StringComparison.OrdinalIgnoreCase)) throw new IOException("Export extension does not match the selected format.");
        if (_fingerprints.ContainsKey(path)) throw new IOException("Choose a separate export file.");
        string parent = Path.GetDirectoryName(path)!; Directory.CreateDirectory(parent);
        string temp = Path.Combine(parent, ".text-export-" + Guid.NewGuid().ToString("N") + ext);
        try {
            if (format == "csv") ExportCsv(temp);
            else if (format == "json") {
                using var stream = File.Create(temp);
                JsonSerializer.Serialize(stream, new { format = "ue-localization-workbench", version = 1, kind = IsLocres ? "locres" : "asset", locresVersion = _locres?.Version, entries = Entries },
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            } else {
                using var writer = new StreamWriter(temp, false, new UTF8Encoding(false, true));
                static string Line(string value) => value.Replace("\r\n", "<cf>").Replace("\r", "<cr>").Replace("\n", "<lf>");
                if (format == "txtNames") writer.WriteLine("[~NAMES-INCLUDED~]//请勿编辑或删除此行。");
                foreach (var entry in Entries) {
                    string name = entry.Namespace.Length == 0 ? entry.Key : entry.Namespace + "::" + entry.Key;
                    writer.WriteLine((format == "txtNames" ? Line(name) + "=" : "") + Line(entry.Text));
                }
            }
            File.Move(temp, path, true);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal void ExportCsv(string path) {
        if (Path.GetFullPath(path).Equals(Input, StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose a separate CSV output.");
        static string Cell(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        if (!Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose a CSV output file.");
        using var writer = new StreamWriter(path, false, new UTF8Encoding(true));
        writer.WriteLine("id,namespace,key,source,translation,source_hash");
        foreach (var e in Entries) writer.WriteLine(string.Join(",", e.Id, Cell(e.Namespace), Cell(e.Key), Cell(e.Original), Cell(e.Text), e.SourceHash));
    }
    internal int ImportCsv(string path, bool apply) {
        var records = CsvRecords.Read(path).ToList(); if (records.Count == 0) throw new IOException("CSV is empty.");
        var header = records[0]; int Col(string key) { int n = Array.FindIndex(header, c => c.Equals(key, StringComparison.OrdinalIgnoreCase)); if (n < 0) throw new IOException("Missing CSV column: " + key); return n; }
        int ns = Col("namespace"), key = Col("key"), source = Col("source"), value = Col("translation"), id = IsLocres ? -1 : Col("id");
        var lookup = IsLocres ? Entries.ToDictionary(e => (e.Namespace, e.Key)) : null;
        var changes = new Dictionary<int, string>();
        foreach (var cells in records.Skip(1)) {
            if (cells.Length != header.Length) throw new IOException("CSV column count mismatch.");
            TextEntry entry = IsLocres ? lookup!.GetValueOrDefault((cells[ns], cells[key])) ?? throw new IOException("Unknown CSV identity.")
                : Entries.Single(e => e.Id == int.Parse(cells[id]));
            if (entry.Original != cells[source] || entry.Key != cells[key]) throw new IOException("CSV source mismatch.");
            if (!entry.Editable && cells[value] != entry.Text) throw new IOException("CSV changes a read-only field.");
            if (!changes.TryAdd(entry.Id, cells[value])) throw new IOException("Duplicate CSV identity.");
        }
        int count = Entries.Count(e => changes.TryGetValue(e.Id, out var v) && e.Text != v);
        if (apply) Commit(Entries.Select(e => changes.TryGetValue(e.Id, out var v) && e.Text != v ? e with { Text = v, Mark = "text" } : e).ToList());
        return count;
    }
    internal string Save(string output) {
        if (!CanSave) throw new IOException("Partially parsed assets are read-only.");
        Validate(Entries); output = Path.GetFullPath(output);
        if (output.Equals(Input, StringComparison.OrdinalIgnoreCase)) throw new IOException("Save to a separate output file.");
        foreach (var pair in _fingerprints) if (!File.Exists(pair.Key) || Hash(pair.Key) != pair.Value) throw new IOException("Source files changed on disk. Reopen the original.");
        if (!Path.GetExtension(output).Equals(Path.GetExtension(Input), StringComparison.OrdinalIgnoreCase)) throw new IOException("Keep the original file extension.");
        var parent = Path.GetDirectoryName(output)!;
        if (IsLocres) {
            Directory.CreateDirectory(parent); string temp = output + ".tmp." + Guid.NewGuid().ToString("N");
            try { _locres!.Write(temp, Entries); Verify(LocresDocument.Read(temp).Entries); File.Move(temp, output, true); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        } else {
            if (Directory.Exists(parent)) throw new IOException("Choose a new asset output directory.");
            string staging = parent + ".tmp." + Guid.NewGuid().ToString("N"); Directory.CreateDirectory(staging);
            try {
                string target = Path.Combine(staging, Path.GetFileName(output)); var asset = new Uexp(Uexp.GetUasset(Input));
                for (int i = 0; i < Entries.Count; i++) asset.Strings[i][1] = Entries[i].Text;
                asset.SaveFile(target);
                foreach (var ext in new[] { ".ubulk", ".uptnl" }) { string side = Path.ChangeExtension(Input, ext); if (File.Exists(side)) File.Copy(side, Path.ChangeExtension(target, ext)); }
                var readback = Open(target); if (!readback.CanSave) throw new IOException("Asset readback is incomplete."); Verify(readback.Entries);
                Directory.Move(staging, parent);
            } finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
        }
        Output = output; Dirty = false; _saved = [.. Entries]; return output;
    }
    private void Verify(List<TextEntry> actual) {
        var expected = IsLocres ? Entries.OrderBy(e => e.Namespace, StringComparer.Ordinal).ThenBy(e => e.Key, StringComparer.Ordinal).ToArray() : Entries.ToArray();
        var read = IsLocres ? actual.OrderBy(e => e.Namespace, StringComparer.Ordinal).ThenBy(e => e.Key, StringComparer.Ordinal).ToArray() : actual.ToArray();
        if (read.Length != expected.Length) throw new IOException("Saved entry count differs.");
        for (int i = 0; i < read.Length; i++) {
            var a = read[i]; var e = expected[i];
            if (a.Namespace != e.Namespace || a.Key != e.Key || a.Text != e.Text || IsLocres && (a.SourceHash != e.SourceHash || _locres!.Version >= 2 && (a.NamespaceHash != e.NamespaceHash || a.KeyHash != e.KeyHash)))
                throw new IOException("Saved content differs at entry " + i);
        }
    }
    internal static int Cli(string[] args) {
        using var json = JsonDocument.Parse(File.ReadAllText(args[1])); var root = json.RootElement;
        var doc = Open(root.GetProperty("input").GetString()!);
        if (root.TryGetProperty("edits", out var edits)) foreach (var edit in edits.EnumerateArray()) doc.Edit(doc.Entries.Single(e => e.Id == edit.GetProperty("id").GetInt32()) with { Text = edit.GetProperty("text").GetString()! });
        if (root.TryGetProperty("merge", out var merge)) doc.Merge(merge.GetProperty("path").GetString()!, merge.GetProperty("mode").GetString()!, true);
        if (root.TryGetProperty("importCsv", out var csv)) doc.ImportCsv(csv.GetString()!, true);
        if (root.TryGetProperty("exportCsv", out csv)) doc.ExportCsv(csv.GetString()!);
        if (root.TryGetProperty("export", out var export)) doc.Export(export.GetProperty("path").GetString()!, export.GetProperty("format").GetString()!);
        if (root.TryGetProperty("rehash", out var rehash)) doc.Rehash(rehash.GetString() == "all");
        if (root.TryGetProperty("commands", out var commands)) foreach (var command in commands.EnumerateArray()) {
            string op = command.GetProperty("op").GetString()!;
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            switch(op) {
                case "undo": doc.Undo(); break;
                case "redo": doc.Undo(true); break;
                case "add": doc.Add(command.GetProperty("namespace").GetString()!, command.GetProperty("key").GetString()!, command.GetProperty("text").GetString()!); break;
                case "delete": doc.Delete(command.GetProperty("ids").EnumerateArray().Select(e => e.GetInt32()).ToHashSet()); break;
                case "replace": doc.Replace(command.GetProperty("query").Deserialize<TextQuery>(options) ?? new(), command.GetProperty("find").GetString()!, command.GetProperty("replacement").GetString()!, true); break;
                case "hashes": doc.SetHashes(command.GetProperty("id").GetInt32(),command.GetProperty("namespaceHash").GetUInt32(),command.GetProperty("keyHash").GetUInt32(),command.GetProperty("sourceHash").GetUInt32()); break;
                case "merge": doc.Merge(command.GetProperty("path").GetString()!,command.GetProperty("mode").GetString()!,true,command.TryGetProperty("keepDifferences",out var keep)&&keep.GetBoolean(),command.TryGetProperty("hashPolicy",out var policy)?policy.GetString()??"all":"all"); break;
                case "keepDifferences": doc.ApplyPlan(doc.PlanKeepDifferences()); break;
                case "filterDelete": doc.ApplyPlan(doc.PlanFilter(command.GetProperty("path").GetString()!,command.TryGetProperty("limit",out var limit)?limit.GetInt32():0,command.TryGetProperty("column",out var column)?column.GetString()??"auto":"auto")); break;
                default: throw new IOException("Unknown text command.");
            }
        }
        if (root.TryGetProperty("output", out var output)) doc.Save(output.GetString()!);
        Console.WriteLine(JsonSerializer.Serialize(doc.View(root.TryGetProperty("query",out var query) ? query.Deserialize<TextQuery>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new() : new()), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })); return 0;
    }
}
