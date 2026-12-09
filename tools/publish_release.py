"""Publish a versioned Windows runtime ZIP after local validation."""
from pathlib import Path
import argparse,hashlib,json,os,subprocess,urllib.error,urllib.parse,urllib.request
ROOT=Path(__file__).resolve().parents[1]
def git(*args):return subprocess.check_output(["git",*args],cwd=ROOT,text=True).strip()
def publish(directory,notes_file=None):
 version=(ROOT/"VERSION").read_text().strip();tag="v"+version
 notes_file=notes_file or ROOT/"docs/releases"/(tag+".md")
 body=notes_file.read_text(encoding="utf-8")
 if not body.strip():raise RuntimeError("Release notes are empty.")
 if git("status","--porcelain"):raise RuntimeError("Commit changes before publishing.")
 commit=git("rev-parse","HEAD")
 if git("rev-parse",tag+"^{commit}")!=commit:raise RuntimeError("The release tag must match HEAD.")
 remote=git("remote","get-url","origin")
 prefix="https://github.com/"
 if not remote.startswith(prefix):raise RuntimeError("origin must be a direct GitHub HTTPS URL.")
 repo=remote[len(prefix):].removesuffix(".git")
 if len(repo.split("/"))!=2:raise RuntimeError("Unexpected repository URL.")
 env={**os.environ,"GIT_TERMINAL_PROMPT":"0","GCM_INTERACTIVE":"never"}
 credential=subprocess.run(["git","-c","credential.interactive=never","credential","fill"],input="protocol=https\nhost=github.com\n\n",cwd=ROOT,env=env,text=True,capture_output=True,timeout=20)
 values=dict(line.split("=",1) for line in credential.stdout.splitlines() if "=" in line)
 token=os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN") or values.get("password")
 if not token:raise RuntimeError("GitHub sign-in is required.")
 def api(path,body=None,method=None):
  request=urllib.request.Request("https://api.github.com"+path,data=None if body is None else json.dumps(body).encode(),method=method,headers={"Authorization":"Bearer "+token,"Accept":"application/vnd.github+json","User-Agent":"UELocalizationExtractor-release","Content-Type":"application/json"})
  with urllib.request.urlopen(request,timeout=60) as stream:return json.load(stream) if stream.status!=204 else None
 info=api("/repos/"+repo)
 if info["private"]:raise RuntimeError("Release target must be public.")
 archive=directory/f"UELocalizationExtractor-{version}-win-x64.zip";sums=directory/"SHA256SUMS.txt"
 hashes={line.split(None,1)[1].strip():line.split(None,1)[0] for line in sums.read_text().splitlines()}
 for path in [archive,directory/"UELocalizationExtractor.exe"]:
  if hashlib.sha256(path.read_bytes()).hexdigest()!=hashes[path.name]:raise RuntimeError("Checksum mismatch: "+path.name)
 try:release=api("/repos/"+repo+"/releases/tags/"+tag)
 except urllib.error.HTTPError as error:
  if error.code!=404:raise
  release=api("/repos/"+repo+"/releases",{"tag_name":tag,"target_commitish":commit,"name":"UELocalizationExtractor "+version,"draft":True,"prerelease":False,"body":body})
 if not release["draft"]:raise RuntimeError("Release is already published; existing assets were preserved.")
 upload=release["upload_url"].split("{",1)[0]
 if urllib.parse.urlsplit(upload).hostname!="uploads.github.com":raise RuntimeError("Unexpected upload host.")
 for path,content_type in [(archive,"application/zip"),(sums,"text/plain")]:
  digest=hashlib.sha256(path.read_bytes()).hexdigest()
  existing=next((a for a in release["assets"] if a["name"]==path.name),None)
  if existing:
   if existing.get("digest")=="sha256:"+digest:continue
   raise RuntimeError("An asset with different content exists: "+path.name)
  print("Uploading "+path.name+" ("+str(path.stat().st_size)+" bytes)",flush=True)
  req=urllib.request.Request(upload+"?"+urllib.parse.urlencode({"name":path.name}),data=path.read_bytes(),method="POST",headers={"Authorization":"Bearer "+token,"Content-Type":content_type,"User-Agent":"UELocalizationExtractor-release"})
  with urllib.request.urlopen(req,timeout=300) as response:asset=json.load(response)
  if asset["size"]!=path.stat().st_size or asset.get("digest","sha256:"+digest)!="sha256:"+digest:raise RuntimeError("Upload verification failed.")
 release=api("/repos/"+repo+"/releases/"+str(release["id"]))
 expected={archive.name,sums.name}
 if not expected<={a["name"] for a in release["assets"] if a["state"]=="uploaded"}:raise RuntimeError("Release uploads incomplete.")
 result=api("/repos/"+repo+"/releases/"+str(release["id"]),{"draft":False},"PATCH")
 print(result["html_url"],flush=True)
 return {"url":result["html_url"],"id":result["id"],"tag":tag,"commit":commit,"assets":[{"name":a["name"],"url":a["browser_download_url"],"bytes":a["size"],"digest":a.get("digest")} for a in result["assets"]]}
if __name__=="__main__":
 parser=argparse.ArgumentParser();parser.add_argument("--directory",required=True,type=Path);parser.add_argument("--notes-file",type=Path);parser.add_argument("--receipt",type=Path);args=parser.parse_args()
 result=publish(args.directory.resolve(),args.notes_file.resolve() if args.notes_file else None)
 if args.receipt:args.receipt.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding="utf-8")

