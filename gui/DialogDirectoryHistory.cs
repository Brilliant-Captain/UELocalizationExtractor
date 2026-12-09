using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace ExtractorGui;
internal sealed class DirectoryHistoryState {
    public string InputDirectory { get; set; } = "";
    public string OutputDirectory { get; set; } = "";
    public string BaselineDirectory { get; set; } = "";
    public string NativeDirectory { get; set; } = "";
    public string AesDirectory {get;set;}="";
    public string UnpackInputDirectory { get; set; } = "";
    public string UnpackOutputDirectory { get; set; } = "";
}
internal sealed class DialogDirectoryHistory {
    internal static readonly Guid InputClientGuid = new("b0ea4098-bb44-4472-a0b0-c4e5b39372d9");
    internal static readonly Guid OutputClientGuid = new("8f586163-6c11-4977-8b49-c595e90966c7");
    internal static readonly Guid BaselineClientGuid = new("fb8a5528-c148-47f8-87f2-ae1a09daab36");
    private readonly string _file;
    private DirectoryHistoryState _state = new();
    public DialogDirectoryHistory(string file) {
        _file=file;
        try { if(File.Exists(file))_state=JsonSerializer.Deserialize<DirectoryHistoryState>(File.ReadAllText(file))??new(); }
        catch(IOException){} catch(JsonException){} catch(UnauthorizedAccessException){}
    }
    private static string? Existing(string? path) => !string.IsNullOrWhiteSpace(path)&&Directory.Exists(path)?Path.GetFullPath(path):null;
    private static string Fallback => Existing(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))??Environment.CurrentDirectory;
    public OpenFolderDialog CreateInputDialog(string? current=null) {
        var directory=Existing(current)??Existing(_state.InputDirectory)??Fallback;
        return new OpenFolderDialog {Title=UiLanguage.Pick("选择已解包的游戏资源目录","Choose an unpacked game resource folder"),ClientGuid=InputClientGuid,InitialDirectory=directory,DefaultDirectory=directory};
    }
    public SaveFileDialog CreateOutputDialog(bool txt,string? current=null) {
        string? currentDirectory=null;
        try { if(!string.IsNullOrWhiteSpace(current))currentDirectory=Path.GetDirectoryName(Path.GetFullPath(current)); }
        catch(ArgumentException){} catch(NotSupportedException){} catch(PathTooLongException){}
        var directory=Existing(currentDirectory)??Existing(_state.OutputDirectory)??Fallback;
        return new SaveFileDialog {Title=UiLanguage.Pick("选择词表保存位置","Choose where to save the table"),ClientGuid=OutputClientGuid,InitialDirectory=directory,DefaultDirectory=directory,
            Filter=txt?UiLanguage.Pick("文本文件 (*.txt)|*.txt","Text files (*.txt)|*.txt"):UiLanguage.Pick("本地化词表 (*.locres)|*.locres","Localization tables (*.locres)|*.locres"),DefaultExt=txt?".txt":".locres",FileName=txt?"Game.txt":"Game.locres"};
    }
    public OpenFileDialog CreateNativeDialog(string? current=null) {
        string? directory=null;
        try {if(!string.IsNullOrWhiteSpace(current))directory=Path.GetDirectoryName(Path.GetFullPath(current));}catch(ArgumentException){}catch(NotSupportedException){}
        directory=Existing(directory)??Existing(_state.NativeDirectory)??Fallback;
        return new OpenFileDialog {Title=UiLanguage.Pick("选择游戏的原生程序","Choose a native game binary"),Filter=UiLanguage.Pick("原生程序 (*.exe;*.dll)|*.exe;*.dll","Native binaries (*.exe;*.dll)|*.exe;*.dll"),CheckFileExists=true,ClientGuid=new Guid("e7e5d960-46fa-4ae9-8b95-761d2bc8e4a1"),InitialDirectory=directory,DefaultDirectory=directory};
    }
    public void RememberNative(string file) {_state.NativeDirectory=Path.GetDirectoryName(Path.GetFullPath(file))??"";Save();}
    public void RememberInput(string directory) { _state.InputDirectory=Path.GetFullPath(directory);Save(); }
    public OpenFileDialog CreateBaselineDialog(string? current=null) {
        string? directory=null;
        try {if(!string.IsNullOrWhiteSpace(current))directory=Path.GetDirectoryName(Path.GetFullPath(current));}
        catch(ArgumentException){} catch(NotSupportedException){} catch(PathTooLongException){}
        directory=Existing(directory)??Existing(_state.BaselineDirectory)??Fallback;
        return new OpenFileDialog {Title=UiLanguage.Pick("选择用于对比的旧词表","Choose a reference localization table"),Filter=UiLanguage.Pick("本地化词表 (*.locres)|*.locres","Localization tables (*.locres)|*.locres"),CheckFileExists=true,Multiselect=false,
            ClientGuid=BaselineClientGuid,InitialDirectory=directory,DefaultDirectory=directory};
    }
    public void RememberBaseline(string file) { _state.BaselineDirectory=Path.GetDirectoryName(Path.GetFullPath(file))??"";Save(); }
    public void RememberOutput(string file) { _state.OutputDirectory=Path.GetDirectoryName(Path.GetFullPath(file))??"";Save(); }
    public OpenFileDialog CreateUnpackFileDialog(string? current=null) {
        var directory=UnpackDirectory(false,current);
        return new OpenFileDialog{Title=UiLanguage.Pick("选择游戏容器","Choose a game container"),Filter="Unreal containers (*.pak;*.utoc;*.ucas)|*.pak;*.utoc;*.ucas",CheckFileExists=true,InitialDirectory=directory,DefaultDirectory=directory,ClientGuid=new("96dd1e25-84ae-4d19-996f-5733862acf1d")};
    }
    public OpenFolderDialog CreateUnpackFolderDialog(bool output,string? current=null) {
        var directory=UnpackDirectory(output,current);
        return new OpenFolderDialog{Title=output?UiLanguage.Pick("选择空的解包输出目录","Choose an empty unpack output folder"):UiLanguage.Pick("选择 Content/Paks 目录","Choose the Content/Paks folder"),InitialDirectory=directory,DefaultDirectory=directory,ClientGuid=output?new("116d8ba6-5dd0-460f-a778-cf8fb4f9a3a"):new("bd8104dc-d3ea-48fa-b353-bb63cb610e80")};
    }
    private string UnpackDirectory(bool output,string? current) {
        string? directory=Existing(current);
        try{if(directory==null&&!string.IsNullOrWhiteSpace(current))directory=Existing(Path.GetDirectoryName(Path.GetFullPath(current)));}catch(ArgumentException){}catch(NotSupportedException){}
        return directory??Existing(output?_state.UnpackOutputDirectory:_state.UnpackInputDirectory)??Fallback;
    }
    public void RememberUnpack(string path,bool output) {
        var directory=Directory.Exists(path)?Path.GetFullPath(path):Path.GetDirectoryName(Path.GetFullPath(path))??"";
        if(output)_state.UnpackOutputDirectory=directory;else _state.UnpackInputDirectory=directory;Save();
    }
    public OpenFileDialog CreateAesDialog(string? current=null) {
        string? parent=null;
        try{if(!string.IsNullOrWhiteSpace(current))parent=Path.GetDirectoryName(Path.GetFullPath(current));}catch(ArgumentException){}catch(NotSupportedException){}
        var directory=Existing(parent)??Existing(_state.AesDirectory)??Fallback;
        return new OpenFileDialog {Title=UiLanguage.Pick("选择用于 AES 扫描的游戏程序","Choose a game binary for AES scanning"),Filter="Windows x64 EXE/DLL (*.exe;*.dll)|*.exe;*.dll",CheckFileExists=true,InitialDirectory=directory,DefaultDirectory=directory,ClientGuid=new("dc51dd34-7a8b-4fb0-9b9c-fd25fc6767c2")};
    }
    public void RememberAes(string path){_state.AesDirectory=Path.GetDirectoryName(Path.GetFullPath(path))??"";Save();}
    private void Save() {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_file))!);
        var temp=_file+".tmp."+Guid.NewGuid().ToString("N");
        try { File.WriteAllText(temp,JsonSerializer.Serialize(_state,new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,_file,true); }
        finally { if(File.Exists(temp))File.Delete(temp); }
    }
}
