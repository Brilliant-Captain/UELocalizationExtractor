"""Publish this clean source repository to the authenticated user's GitHub account.
Uses Git Credential Manager or GH_TOKEN/GITHUB_TOKEN; credentials are never printed.
"""
from pathlib import Path
import json,os,subprocess,urllib.request,urllib.error
ROOT=Path(__file__).resolve().parents[1];NAME="UELocalizationExtractor"
def git(*args):return subprocess.check_output(["git",*args],cwd=ROOT,text=True).strip()
def main():
 if git("status","--porcelain"):raise RuntimeError("Commit local changes before publishing.")
 env={**os.environ,"GIT_TERMINAL_PROMPT":"0","GCM_INTERACTIVE":"never"}
 response=subprocess.run(["git","-c","credential.interactive=never","credential","fill"],input="protocol=https\nhost=github.com\n\n",cwd=ROOT,env=env,text=True,capture_output=True,timeout=20)
 values=dict(line.split("=",1) for line in response.stdout.splitlines() if "=" in line)
 token=os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN") or values.get("password")
 if not token:raise RuntimeError("Sign in to GitHub through Git Credential Manager first.")
 def api(path,body=None):
  req=urllib.request.Request("https://api.github.com"+path,data=None if body is None else json.dumps(body).encode(),headers={"Authorization":"Bearer "+token,"Accept":"application/vnd.github+json","User-Agent":NAME,"Content-Type":"application/json"})
  try:
   with urllib.request.urlopen(req,timeout=30) as stream:return json.load(stream)
  except urllib.error.HTTPError as error:
   if error.code==401:raise RuntimeError("GitHub credentials expired. Sign in again; no repository was published.") from None
   raise
 account=api("/user")["login"];url=f"https://github.com/{account}/{NAME}.git"
 remotes=git("remote").splitlines()
 if "origin" in remotes and git("remote","get-url","origin").removesuffix(".git")!=url.removesuffix(".git"):raise RuntimeError("origin points elsewhere; preserve it and review before publishing.")
 try:repo=api(f"/repos/{account}/{NAME}")
 except urllib.error.HTTPError as error:
  if error.code!=404:raise
  repo=api("/user/repos",{"name":NAME,"description":"Unreal Engine localization extraction, batch translation and font workspace | 虚幻引擎本地化提取器","private":False,"auto_init":False})
 if repo["private"]:raise RuntimeError("Existing repository is private; visibility was left unchanged.")
 if "origin" not in remotes:subprocess.run(["git","remote","add","origin",url],cwd=ROOT,check=True)
 subprocess.run(["git","push","-u","origin","main"],cwd=ROOT,check=True)
 print(repo["html_url"])
if __name__=="__main__":
 try:main()
 except Exception as error:raise SystemExit(str(error))

