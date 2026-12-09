"""Collect licenses of the locked Rust dependency graph into the payload."""
import subprocess,json,shutil
from pathlib import Path
r=Path(__file__).resolve().parents[1]
out=r/'third_party/unpack-licenses';out.mkdir(exist_ok=True)
data=json.loads(subprocess.check_output(['cargo','metadata','--manifest-path',str(r/'third_party/retoc/Cargo.toml'),'--locked','--format-version','1','--filter-platform','x86_64-pc-windows-msvc'],text=True,encoding='utf-8'))
manifest=[]
for package in data['packages']:
    root=Path(package['manifest_path']).parent
    candidates=[]
    for base in [root,root.parent] if str(root).startswith(str(r/'third_party')) else [root]:
        candidates += [p for p in base.iterdir() if p.is_file() and p.name.upper().startswith(('LICENSE','LICENCE','COPYING','NOTICE','UNLICENSE'))]
    dest=out/(package['name']+'-'+package['version']);dest.mkdir(exist_ok=True)
    for p in set(candidates):shutil.copy2(p,dest/p.name)
    manifest.append({k:package.get(k) for k in ['name','version','license','repository','source']})
(out/'dependencies.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
shutil.copy2(r/'third_party/retoc/WORKBENCH-CHANGES.md',out/'WORKBENCH-CHANGES.md')
print('Dependency licenses:',len(manifest))
