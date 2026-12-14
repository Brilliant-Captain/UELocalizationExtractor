"""Create the end-user Windows ZIP and checksums from the published executable."""
import argparse,hashlib,zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def package(exe,out):
 version=(ROOT/"VERSION").read_text().strip();out.mkdir(parents=True,exist_ok=True)
 name=f"UELocalizationExtractor-{version}-win-x64.zip";archive=out/name
 members={"UELocalizationExtractor.exe":exe,"启动.cmd":ROOT/"启动.cmd","VERSION":ROOT/"VERSION","tools/launch.ps1":ROOT/"tools/launch.ps1","LICENSE":ROOT/"LICENSE"}
 for filename in ["README.md","README.en.md","CONTRIBUTING.md","THIRD_PARTY.md","RAW_TEXT_SIGNATURES.md"]:
  members[filename]=ROOT/filename
 # Root documentation is shared with the repository; nested working notes are excluded.
 for path in sorted((ROOT/"docs").glob("*.md")):
  members["docs/"+path.name]=path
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

