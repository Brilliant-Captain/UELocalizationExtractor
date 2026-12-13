"""Create the end-user Windows ZIP and checksums from the published executable."""
import argparse,hashlib,zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def package(exe,out):
 version=(ROOT/"VERSION").read_text().strip();out.mkdir(parents=True,exist_ok=True)
 name=f"UELocalizationExtractor-{version}-win-x64.zip";archive=out/name
 members={"UELocalizationExtractor.exe":exe,"启动.cmd":ROOT/"启动.cmd","VERSION":ROOT/"VERSION","tools/launch.ps1":ROOT/"tools/launch.ps1","README.md":ROOT/"docs/runtime.zh-CN.md","README.en.md":ROOT/"docs/runtime.en.md","LICENSE":ROOT/"LICENSE","THIRD_PARTY.md":ROOT/"THIRD_PARTY.md","docs/guide.zh-CN.md":ROOT/"docs/guide.zh-CN.md","docs/guide.en.md":ROOT/"docs/guide.en.md","docs/ai-translation.zh-CN.md":ROOT/"docs/ai-translation.zh-CN.md","docs/ai-translation.en.md":ROOT/"docs/ai-translation.en.md"}
 for language in ["zh-CN","en"]:members["docs/structured-assets."+language+".md"]=ROOT/("docs/structured-assets."+language+".md")
 for language in ["zh-CN","en"]:members["docs/offline-fonts."+language+".md"]=ROOT/("docs/offline-fonts."+language+".md")
 for language in ['zh-CN','en']:members['docs/images.'+language+'.md']=ROOT/('docs/images.'+language+'.md')
 with zipfile.ZipFile(archive,"w",zipfile.ZIP_DEFLATED) as z:
  for member,path in members.items():z.write(path,member)
 with zipfile.ZipFile(archive) as z:
  assert z.testzip() is None
  assert hashlib.sha256(z.read("UELocalizationExtractor.exe")).digest()==hashlib.sha256(exe.read_bytes()).digest()
 hashes={exe.name:hashlib.sha256(exe.read_bytes()).hexdigest(),name:hashlib.sha256(archive.read_bytes()).hexdigest()}
 (out/"SHA256SUMS.txt").write_text("".join(f"{sha}  {name}\n" for name,sha in hashes.items()),encoding="ascii")
 print(archive);return archive
if __name__=="__main__":
 p=argparse.ArgumentParser();p.add_argument("--exe",required=True,type=Path);p.add_argument("--output",required=True,type=Path);a=p.parse_args();package(a.exe,a.output)

