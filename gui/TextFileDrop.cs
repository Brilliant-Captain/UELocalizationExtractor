using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace ExtractorGui;
public partial class MainWindow {
    private async Task HandleTextDrop(CoreWebView2WebMessageReceivedEventArgs args) {
        try {
            if (_running || _aiActive || _aiWorker) throw new IOException(UiLanguage.Pick("请等待当前任务完成后再拖入文件。", "Wait for the current task before dropping a file."));
            if (args.AdditionalObjects.Count != 1 || args.AdditionalObjects[0] is not CoreWebView2File file)
                throw new IOException(UiLanguage.Pick("请每次拖入一个文本资源文件。", "Drop one text resource file at a time."));
            string path = file.Path;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                throw new IOException(UiLanguage.Pick("拖入的文件路径无效。", "The dropped file path is invalid."));
            if (Path.GetExtension(path).ToLowerInvariant() is not (".locres" or ".uasset" or ".umap"))
                throw new IOException(UiLanguage.Pick("请拖入 Locres、Uasset 或 Umap 文件。", "Drop a Locres, Uasset or Umap file."));
            await HandleTextWorkbench(JsonSerializer.SerializeToElement(new { op = "open" }), path);
        } catch (Exception ex) { Send(new { type = "textDropError", text = ex.Message }); }
    }
}
