using System.Diagnostics;
namespace ExtractorGui;
internal static class AesWebLinks {
    internal static string GetUrl(string id)=>id switch {
        "dumpster"=>"https://illusory.dev/aesdumpster/",
        "collection"=>"https://cs.rin.ru/forum/viewtopic.php?f=10&t=100672",
        _=>throw new ArgumentException("Unknown AES resource.")
    };
}
public partial class MainWindow {
    private string? _lastAesWebsite;
    private void OpenAesWebsite(string id) {
        var url=AesWebLinks.GetUrl(id);
        if(_smoke){_lastAesWebsite=url;return;}
        Process.Start(new ProcessStartInfo(url){UseShellExecute=true})?.Dispose();
    }
}
