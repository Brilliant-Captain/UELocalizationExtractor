using System.IO;
using System.Text;
using UE4localizationsTool.Core.Hash;

namespace ExtractorGui;

internal record TextEntry(int Id, string Namespace, string Key, string Text, string Original,
    uint NamespaceHash = 0, uint KeyHash = 0, uint SourceHash = 0, bool Editable = true, string Mark = "");

// The upstream parsers handle assets; this bounded locres adapter preserves zero hashes,
// shared strings, literal line-break markers, and the source format across editing.
internal sealed class LocresDocument {
    internal static readonly byte[] Magic = Convert.FromHexString("0E147475674A03FC4A15909DC3377F1B");
    internal byte Version { get; set; }
    internal bool HasHeader { get; set; }
    internal List<TextEntry> Entries { get; set; } = [];
    private const int Limit = 1_000_000;

    internal static LocresDocument Read(string path) {
        using var stream = File.OpenRead(path);
        if (stream.Length > 256L * 1024 * 1024) throw new IOException("Locres exceeds 256 MiB.");
        using var reader = new BinaryReader(stream);
        var doc = new LocresDocument();
        doc.HasHeader = stream.Length >= 17 && reader.ReadBytes(16).SequenceEqual(Magic);
        if (doc.HasHeader) doc.Version = reader.ReadByte(); else stream.Position = 0;
        if (doc.Version > 3) throw new IOException("Unsupported locres version.");
        var strings = new List<string>(); long pool = stream.Length;
        if (doc.Version >= 1) {
            pool = reader.ReadInt64(); long index = stream.Position;
            if (pool != -1) {
                if (pool < index || pool > stream.Length - 4) throw new IOException("Invalid locres string pool offset.");
                stream.Position = pool;
                int count = Count(reader);
                for (int i = 0; i < count; i++) { strings.Add(ReadString(reader)); if (doc.Version >= 2) reader.ReadInt32(); }
            } else pool = stream.Length;
            stream.Position = index;
        }
        int expected = doc.Version >= 2 ? Count(reader) : -1;
        int namespaces = Count(reader);
        var identities = new HashSet<(string, string)>();
        for (int n = 0; n < namespaces; n++) {
            uint nh = doc.Version >= 2 ? reader.ReadUInt32() : 0;
            string ns = ReadString(reader); int keys = Count(reader);
            if ((long)doc.Entries.Count + keys > Limit) throw new IOException("Too many locres entries.");
            for (int k = 0; k < keys; k++) {
                uint kh = doc.Version >= 2 ? reader.ReadUInt32() : 0;
                string key = ReadString(reader); uint sh = reader.ReadUInt32(); string value;
                if (doc.Version == 0) value = ReadString(reader);
                else { int si = reader.ReadInt32(); if (si < 0 || si >= strings.Count) throw new IOException("Invalid locres string index."); value = strings[si]; }
                if (!identities.Add((ns, key))) throw new IOException("Duplicate locres namespace/key.");
                doc.Entries.Add(new(doc.Entries.Count, ns, key, value, value, nh, kh, sh));
            }
        }
        if (expected >= 0 && expected != doc.Entries.Count) throw new IOException("Locres entry count mismatch.");
        if (doc.Version >= 1 && stream.Position > pool) throw new IOException("Overlapping locres index and string pool.");
        return doc;
    }

    private static int Count(BinaryReader reader) {
        int value = reader.ReadInt32();
        if (value < 0 || value > Limit || value > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new IOException("Invalid locres count.");
        return value;
    }
    private static string ReadString(BinaryReader reader) {
        int length = reader.ReadInt32(); if (length == 0) return "";
        long bytes = length < 0 ? -(long)length * 2 : length;
        if (bytes > 4 * 1024 * 1024 || bytes > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new IOException("Invalid Unreal string length.");
        var data = reader.ReadBytes((int)bytes);
        if (data[^1] != 0 || (length < 0 && data[^2] != 0)) throw new IOException("Unterminated Unreal string.");
        return length < 0 ? new UnicodeEncoding(false, false, true).GetString(data, 0, data.Length - 2)
            : Encoding.Latin1.GetString(data, 0, data.Length - 1);
    }
    private static void WriteString(BinaryWriter writer, string value) {
        if (value.Length == 0) { writer.Write(0); return; }
        if (value.All(c => c < 128)) { writer.Write(value.Length + 1); writer.Write(Encoding.ASCII.GetBytes(value)); writer.Write((byte)0); }
        else { var bytes = new UnicodeEncoding(false, false, true).GetBytes(value); writer.Write(-(bytes.Length / 2 + 1)); writer.Write(bytes); writer.Write((ushort)0); }
    }
    internal uint IdentityHash(string value) {
        if (Version < 2 || value.Length == 0) return 0;
        if (Version == 2) return value.StrCrc32();
        ulong h = CityHash.Init.CityHash64(Encoding.Unicode.GetBytes(value));
        return unchecked((uint)h + (uint)(h >> 32) * 23);
    }
    internal void Write(string path, IReadOnlyList<TextEntry> entries) {
        using var stream = File.Create(path); using var writer = new BinaryWriter(stream);
        if (HasHeader || Version > 0) { writer.Write(Magic); writer.Write(Version); }
        long poolOffset = stream.Position; if (Version > 0) writer.Write(0L);
        if (Version >= 2) writer.Write(entries.Count);
        var groups = entries.GroupBy(e => e.Namespace).ToArray(); writer.Write(groups.Length);
        var pool = new List<(string Text, int Refs)>(); var indexes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var group in groups) {
            if (Version >= 2) {
                if (group.Select(e => e.NamespaceHash).Distinct().Skip(1).Any()) throw new IOException("Namespace hashes must agree.");
                writer.Write(group.First().NamespaceHash);
            }
            WriteString(writer, group.Key); writer.Write(group.Count());
            foreach (var entry in group) {
                if (Version >= 2) writer.Write(entry.KeyHash);
                WriteString(writer, entry.Key); writer.Write(entry.SourceHash);
                if (Version == 0) WriteString(writer, entry.Text);
                else {
                    if (!indexes.TryGetValue(entry.Text, out int si)) { si = pool.Count; indexes.Add(entry.Text, si); pool.Add((entry.Text, 0)); }
                    pool[si] = (entry.Text, pool[si].Refs + 1); writer.Write(si);
                }
            }
        }
        if (Version > 0) {
            long position = stream.Position; writer.Write(pool.Count);
            foreach (var item in pool) { WriteString(writer, item.Text); if (Version >= 2) writer.Write(item.Refs); }
            stream.Position = poolOffset; writer.Write(position);
        }
    }
}
