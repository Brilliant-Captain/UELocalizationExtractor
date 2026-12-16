using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace ExtractorGui;
public partial class MainWindow {
    private TextWorkbench? _workbench;
    private bool _textDraftDirty;
    private TextQuery _textQuery = new();
    private string? _textMerge;
    private string? _textFilter;
    private TextChangePlan? _textPlan;
    private bool ConfirmText(string zh, string en) => MessageBox.Show(this, UiLanguage.Pick(zh, en),
        UiLanguage.Pick("文本工作台", "Text workbench"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    private string? PickTextFile(string filter, bool save = false, string name = "") {
        if (save) {
            var picker = new SaveFileDialog { Filter = filter, FileName = name, OverwritePrompt = true, AddExtension = true,
                InitialDirectory = _workbench == null ? "" : Path.GetDirectoryName(_workbench.Input) ?? "" };
            return picker.ShowDialog(this) == true ? picker.FileName : null;
        }
        var open = new OpenFileDialog { Filter = filter, CheckFileExists = true,
            InitialDirectory = _workbench == null ? "" : Path.GetDirectoryName(_workbench.Input) ?? "" };
        return open.ShowDialog(this) == true ? open.FileName : null;
    }
    private void SendTextView() { if (_workbench != null) Send(new { type = "textState", state = _workbench.View(_textQuery) }); }
    private async Task HandleTextWorkbench(JsonElement message, string? droppedPath = null) {
        string op = message.GetProperty("op").GetString() ?? "";
        if (op == "query") {
            _textQuery = message.GetProperty("query").Deserialize<TextQuery>(Json) ?? new();
            if (!_running) { try { SendTextView(); } catch (Exception ex) { Send(new { type = "textError", text = ex.Message }); } }
            return;
        }
        if (_running) return;
        _running = true; Send(new { type = "textBusy", busy = true });
        try {
            string Str(string key) => message.TryGetProperty(key, out var p) ? p.GetString() ?? "" : "";
            HashSet<int> Ids() => message.GetProperty("ids").EnumerateArray().Select(e => e.GetInt32()).ToHashSet();
            if (op == "open") {
                if ((_workbench?.Dirty == true || _textDraftDirty) && !ConfirmText("当前修改尚未另存，放弃修改并打开其他文件？", "Discard unsaved changes and open another file?")) return;
                string? path = droppedPath ?? (_smoke && Str("path").Length > 0 ? Str("path") : PickTextFile("Unreal text (*.locres;*.uasset;*.umap)|*.locres;*.uasset;*.umap"));
                if (path == null) return;
                var doc = await Task.Run(() => TextWorkbench.Open(path)); _workbench = doc; _textQuery = new(PageSize: _textQuery.PageSize); _textMerge = null; _textPlan=null; _textDraftDirty = false;
                Send(new { type = "textOpened" });
            } else {
                var doc = _workbench ?? throw new IOException("Open a document first.");
                switch (op) {
                    case "select":
                        var selected = new HashSet<int>();
                        foreach (var range in Str("ranges").Replace('，', ',').Split(',', StringSplitOptions.RemoveEmptyEntries)) {
                            var parts = range.Trim().Split('-');
                            if (parts.Length > 2 || !int.TryParse(parts[0], out int first) || first < 1) throw new IOException("Invalid row range.");
                            int last = first;
                            if (parts.Length == 2 && (!int.TryParse(parts[1], out last) || last < first)) throw new IOException("Invalid row range.");
                            selected.UnionWith(doc.Entries.Where(e => e.Id + 1 >= first && e.Id + 1 <= last).Select(e => e.Id));
                        }
                        Send(new { type = "textSelection", ids = selected }); break;
                    case "edit": doc.Edit(message.GetProperty("entry").Deserialize<TextEntry>(Json) ?? throw new IOException("Missing entry.")); break;
                    case "undo": doc.Undo(); break;
                    case "redo": doc.Undo(true); break;
                    case "add": doc.Add(Str("namespace"), Str("key"), Str("text")); break;
                    case "delete":
                        var ids = Ids(); ids.IntersectWith(doc.Entries.Select(e=>e.Id));
                        if (ids.Count>0&&ConfirmText($"删除选中的 {ids.Count} 条记录？可撤销。", $"Delete {ids.Count} selected entries? This can be undone.")) {
                            doc.Delete(ids);Send(new{type="textSelection",ids=Array.Empty<int>()});
                        }
                        break;
                    case "hashes": doc.SetHashes(message.GetProperty("id").GetInt32(), message.GetProperty("namespaceHash").GetUInt32(), message.GetProperty("keyHash").GetUInt32(), message.GetProperty("sourceHash").GetUInt32()); break;
                    case "rehash":
                        bool source = Str("scope") == "all";
                        if (ConfirmText(source ? "重算身份及原文哈希？原文哈希会按当前文本生成，可能影响游戏匹配。" : "重算命名空间与键哈希？原文哈希保持原值。",
                            source ? "Recalculate identity and source hashes from current text? This may change game matching." : "Recalculate namespace/key hashes while preserving source hashes?")) doc.Rehash(source); break;
                    case "replace":
                        int count = await Task.Run(() => doc.Replace(_textQuery, Str("find"), Str("replacement"), false));
                        if (count > 0 && ConfirmText($"在筛选结果中替换 {count} 条记录？可撤销。", $"Replace text in {count} filtered entries? This can be undone."))
                            await Task.Run(() => doc.Replace(_textQuery, Str("find"), Str("replacement"), true));
                        Send(new { type = "textNotice", text = count == 0 ? "没有匹配的修改" : "替换检查完成" }); break;
                    case "pickMerge":
                        var merge = PickTextFile("Locres (*.locres)|*.locres"); if (merge != null) { _textMerge = merge; _textPlan=null; Send(new { type = "textMergeFile", path = merge }); } break;
                    case "previewMerge":
                        _textPlan=null;
                        if(_textMerge==null)throw new IOException("Choose a reference Locres first.");
                        _textPlan=await Task.Run(()=>doc.PlanMerge(_textMerge,Str("mode"),message.TryGetProperty("keepDifferences",out var keep)&&keep.GetBoolean(),Str("hashPolicy").Length==0?"all":Str("hashPolicy")));
                        Send(new{type="textPlan",plan=_textPlan.Preview()});break;
                    case "pickFilter":
                        var filter=PickTextFile("Filter lists (*.locres;*.json;*.csv)|*.locres;*.json;*.csv");
                        if(filter!=null){_textFilter=filter;_textPlan=null;Send(new{type="textFilterFile",path=filter});}break;
                    case "previewFilter":
                        _textPlan=null;
                        if(_textFilter==null)throw new IOException("Choose a filter list first.");
                        int limit=message.GetProperty("limit").GetInt32();
                        _textPlan=await Task.Run(()=>doc.PlanFilter(_textFilter,limit,Str("column").Length==0?"auto":Str("column")));
                        Send(new{type="textPlan",plan=_textPlan.Preview()});break;
                    case "previewKeep":
                        _textPlan=null;
                        _textPlan=doc.PlanKeepDifferences();Send(new{type="textPlan",plan=_textPlan.Preview()});break;
                    case "applyPlan":
                        var plan=_textPlan??throw new IOException("Preview the operation first.");
                        if(plan.Id!=Str("id")||plan.Revision!=doc.Revision)throw new IOException(UiLanguage.Pick("词表或预览已变化，请重新预览。","The document or preview changed. Preview again."));
                        if(plan.Changed+plan.Removed>0&&ConfirmText($"修改 {plan.Changed} 条，删除 {plan.Removed} 条，最终保留 {plan.Rows.Count} 条。确认执行？可撤销。",$"Change {plan.Changed}, delete {plan.Removed}, keep {plan.Rows.Count} entries. Apply? This can be undone.")) {
                            doc.ApplyPlan(plan);_textPlan=null;Send(new{type="textPlanApplied",changed=plan.Changed,removed=plan.Removed});Send(new{type="textSelection",ids=Array.Empty<int>()});
                        }break;
                    case "merge":
                        if (_textMerge == null) throw new IOException("Choose a reference locres first.");
                        int changes = await Task.Run(() => doc.Merge(_textMerge, Str("mode"), false));
                        if (changes > 0 && ConfirmText($"本次操作将影响 {changes} 条记录（命名空间哈希同步作用于整个命名空间）。继续？", $"This affects {changes} entries; namespace hash updates apply to the whole namespace. Continue?"))
                            await Task.Run(() => doc.Merge(_textMerge, Str("mode"), true));
                        Send(new { type = "textNotice", text = changes == 0 ? "没有匹配的修改" : "合并检查完成" }); break;
                    case "import": case "importAll":
                        if(_textDraftDirty)throw new IOException(UiLanguage.Pick("当前编辑尚未应用，请先应用或还原。","Apply or discard the current draft first."));
                        var importPath = droppedPath ?? (_smoke&&Str("path").Length>0?Str("path"):PickTextFile(op=="import"?"CSV (*.csv)|*.csv":"Text (*.csv;*.txt;*.json)|*.csv;*.txt;*.json|CSV (*.csv)|*.csv|TXT (*.txt)|*.txt|JSON (*.json)|*.json"));
                        if(importPath==null)break;
                        var importPlan=await Task.Run(()=>doc.PlanImport(importPath));
                        if(importPlan.Changed==0){Send(new{type="textNotice",text=UiLanguage.Pick("没有匹配的修改","No matching changes")});break;}
                        if(ConfirmText($"导入 {importPlan.Changed} 条文本修改？旧版 CSV 空译文跳过；标准 CSV、TXT 和 JSON 中的空文本按空值导入。",$"Import {importPlan.Changed} text changes? Legacy CSV skips blank translations; standard CSV, TXT and JSON apply empty values.")) {
                            doc.ApplyPlan(importPlan);Send(new{type="textNotice",text=UiLanguage.Pick($"已导入 {importPlan.Changed} 条文本修改，可撤销。",$"Imported {importPlan.Changed} text changes. Undo is available.")});
                        }break;
                    case "export":
                        string format = Str("format"); if (format.Length == 0) format = "csv";
                        string extension = TextWorkbench.ExportExtension(format);
                        var exportOut = PickTextFile(format.ToUpperInvariant() + " (*" + extension + ")|*" + extension, true, Path.GetFileNameWithoutExtension(doc.Input) + ".edit" + extension);
                        if (exportOut != null) { await Task.Run(() => doc.Export(exportOut, format)); Send(new { type = "textNotice", text = "全部文本已导出" }); } break;
                    case "save":
                        string? output;
                        if (doc.IsLocres) output = PickTextFile("Locres (*.locres)|*.locres", true, Path.GetFileNameWithoutExtension(doc.Input) + ".edited.locres");
                        else {
                            var folder = new OpenFolderDialog { Title = UiLanguage.Pick("选择输出位置，将新建独立资源目录", "Choose a location for a new asset folder") };
                            output = folder.ShowDialog(this) == true ? Path.Combine(folder.FolderName, Path.GetFileNameWithoutExtension(doc.Input) + ".edited-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), Path.GetFileName(doc.Input)) : null;
                        }
                        if (output != null) { await Task.Run(() => doc.Save(output)); Send(new { type = "textNotice", text = "已保存并通过回读校验" }); } break;
                    case "output": if (File.Exists(doc.Output)) OpenFolder(Path.GetDirectoryName(doc.Output)!); break;
                    default: throw new IOException("Unknown text operation.");
                }
            }
            SendTextView();
        } catch (Exception ex) { Send(new { type = droppedPath == null ? "textError" : "textDropError", text = ex.Message }); }
        finally { _running = false; Send(new { type = "textBusy", busy = false }); }
    }
}
