using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
namespace ExtractorGui;
internal static class Bundle {
    public static string Root {get;private set;}="";
    public static string Engine=>Path.Combine(Root,"engine","UELocalizationExtractor.Core.exe");
    public static void Ensure() {
        using var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("Workbench.Payload")??throw new IOException("Embedded payload missing.");
        using var memory=new MemoryStream();resource.CopyTo(memory);var data=memory.ToArray();var id=Convert.ToHexString(SHA256.HashData(data))[..24];
        Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","payload",id);
        using var mutex=new Mutex(false,"Local\\UE4TextWorkbench-"+id);bool held=false;
        try {
            try{held=mutex.WaitOne(TimeSpan.FromSeconds(60));}catch(AbandonedMutexException){held=true;}
            if(!held)throw new IOException("Payload is busy, please retry.");
            Directory.CreateDirectory(Root);var prefix=Path.GetFullPath(Root)+Path.DirectorySeparatorChar;
            using var zip=new ZipArchive(new MemoryStream(data),ZipArchiveMode.Read);
            foreach(var entry in zip.Entries) {
                if(string.IsNullOrEmpty(entry.Name))continue;
                var target=Path.GetFullPath(Path.Combine(Root,entry.FullName.Replace('/',Path.DirectorySeparatorChar)));
                if(!target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid embedded resource path.");
                using var source=entry.Open();using var content=new MemoryStream();source.CopyTo(content);var bytes=content.ToArray();
                if(File.Exists(target)&&CryptographicOperations.FixedTimeEquals(SHA256.HashData(File.ReadAllBytes(target)),SHA256.HashData(bytes)))continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);var temp=target+".tmp."+Guid.NewGuid().ToString("N");File.WriteAllBytes(temp,bytes);File.Move(temp,target,true);
            }
        }finally{if(held)mutex.ReleaseMutex();}
    }
}
internal static class Program {
    [DllImport("kernel32.dll")]private static extern bool FreeConsole();
    [DllImport("kernel32.dll")]private static extern uint GetConsoleProcessList([Out] uint[] list,uint count);
    [STAThread]public static int Main(string[] args) {
        bool gui=WorkbenchCli.IsGuiPath(args)||args.Length==0||args[0]=="--gui"||args[0].StartsWith("--smoke-",StringComparison.Ordinal);
        try {
            if(gui){var ids=new uint[2];if(GetConsoleProcessList(ids,2)==1)FreeConsole();}
            if(!gui&&WorkbenchCli.Handles(args[0]))return WorkbenchCli.Run(args);
            if(!gui&&args[0]=="--ai-settings")return AiAppSettings.Cli(args);
            if(!gui&&args[0]=="--ai-translation")return AiActions.Cli(args);
            if(!gui&&args[0]=="--text-workbench")return TextWorkbench.Cli(args);
            if(!gui&&args[0]=="--translation-format")return TranslationFormats.Cli(args);
            if(!gui&&(args.SequenceEqual(new[]{"--version"})||args.SequenceEqual(new[]{"--cli","--version"}))){Console.WriteLine("UELocalizationExtractor Workbench "+ApplicationUpdates.CurrentVersion);return 0;}
            Bundle.Ensure();
            if(!gui&&args[0]=="--project")return ProjectOperations.Cli(args);
            if(!gui&&args[0]=="--scan-aes")return AesScanner.Cli(args);
            if(!gui&&(args[0] is "--inspect-containers" or "--unpack"))return ContainerUnpacker.Cli(args);
            if(!gui){
                var start=new ProcessStartInfo(Bundle.Engine){UseShellExecute=false};
                foreach(var arg in args.Skip(args[0]=="--cli"?1:0))start.ArgumentList.Add(arg);
                using var process=Process.Start(start)??throw new IOException("Engine did not start.");process.WaitForExit();return process.ExitCode;
            }
            var app=new App();app.InitializeComponent();var window=new MainWindow(args);app.MainWindow=window;return app.Run(window);
        }catch(Exception ex){
            if(args.Length>=3&&args[0].StartsWith("--smoke-")){File.WriteAllText(args[2]+".gui-test-error.txt",ex.ToString());return 1;}
            if(gui)MessageBox.Show(ex.Message,"虚幻引擎本地化提取器",MessageBoxButton.OK,MessageBoxImage.Error);else Console.Error.WriteLine("ERROR: "+ex.Message);return 1;
        }
    }
}
