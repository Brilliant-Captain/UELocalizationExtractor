"""Download the pinned release-only ICU libraries; never execute downloaded content."""
from pathlib import Path
import hashlib,json,urllib.request,tempfile,os,shutil
root=Path(__file__).resolve().parents[1]
for item in json.loads((root/"dependencies.json").read_text(encoding="utf-8"))["downloads"]:
 target=root/item["path"]
 if target.is_file() and hashlib.sha256(target.read_bytes()).hexdigest()==item["sha256"]:continue
 target.parent.mkdir(parents=True,exist_ok=True)
 cache=os.environ.get("UELE_DEPENDENCY_CACHE")
 if cache:
  cached=Path(cache)/target.name
  if cached.is_file() and hashlib.sha256(cached.read_bytes()).hexdigest()==item["sha256"]:
   shutil.copy2(cached,target);continue
 fd,name=tempfile.mkstemp(prefix=".dependency-",dir=target.parent);os.close(fd);temp=Path(name)
 try:
  with urllib.request.urlopen(item["url"],timeout=120) as source,temp.open("wb") as output:
   while chunk:=source.read(1024*1024):output.write(chunk)
  if hashlib.sha256(temp.read_bytes()).hexdigest()!=item["sha256"]:raise ValueError("Dependency SHA256 mismatch: "+item["path"])
  temp.replace(target)
 finally:temp.unlink(missing_ok=True)
print("Pinned dependencies verified.")

