import argparse, json, zipfile, hashlib
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('--engine', required=True)
p.add_argument('--crt', required=True)
p.add_argument('--unpack', required=True)
a = p.parse_args()
r = Path(__file__).resolve().parents[1]
version = (r / 'VERSION').read_text().strip()
stamp = r / 'web/dist/version.json'
if not stamp.is_file() or json.loads(stamp.read_text()).get('version') != version:
    raise SystemExit('Frontend version differs from VERSION. Rebuild the frontend before packaging.')
if not (r / 'web/dist/index.html').is_file():
    raise SystemExit('Frontend entry point missing. Rebuild the frontend before packaging.')
engine, crt = Path(a.engine), Path(a.crt)
files = {'engine/UELocalizationExtractor.Core.exe': engine, 'engine/capstone.dll':r/'third_party/capstone/capstone.dll', 'licenses/capstone-LICENSE.TXT':r/'third_party/capstone/LICENSE.TXT'}
files['unpack/retoc.exe']=Path(a.unpack)
codec=r/'third_party/audio/BinkAudioCodec.dll'
if hashlib.sha256(codec.read_bytes()).hexdigest()!='4d52a085e7b2aebf48431cd4ecd1904ae8b560aa751d723b044a9a64b3aaca1b':raise SystemExit('Audio codec checksum mismatch.')
files['audio/BinkAudioCodec.dll']=codec
files['licenses/audio/NOTICE.txt']=r/'third_party/audio/NOTICE.txt'

for f in (r/'third_party/unpack-licenses').rglob('*'):
    if f.is_file(): files['licenses/unpack/'+f.relative_to(r/'third_party/unpack-licenses').as_posix()]=f
for f in (r/'third_party/ai-licenses').glob('*'):
    if f.is_file(): files['licenses/ai/'+f.name]=f
for f in crt.glob('*.dll'):
    files['engine/' + f.name] = f
    files['unpack/' + f.name] = f
for f in sorted((r / 'web/dist').rglob('*')):
    if f.is_file():
        files['web/' + f.relative_to(r / 'web/dist').as_posix()] = f
for f in (r/'third_party/texture-licenses').glob('*'):
    if f.is_file(): files['licenses/textures/'+f.name]=f
for f in (r/'third_party/structured-licenses').glob('*'):
    if f.is_file(): files['licenses/structured/'+f.name]=f
files['licenses/UE4LocalizationsTool-MIT.txt']=r/'third_party/ue4-localizations/LICENSE'
files['licenses/ICU-LICENSE.txt']=r/'lib/ICU-LICENSE.txt'
files['licenses/UELocalizationExtractor-LICENSE.txt'] = r / 'LICENSE'
files['licenses/shadcn-ui-MIT.txt'] = r / 'web/public/licenses/shadcn-ui.txt'
for f in (r / 'web/node_modules').rglob('*'):
    if f.is_file() and f.name.lower() in ['license', 'license.md', 'license.txt', 'ofl.txt', 'notice', 'notice.txt']:
        files['licenses/npm/' + f.relative_to(r / 'web/node_modules').as_posix()] = f
nuget = Path.home() / '.nuget/packages/microsoft.web.webview2/1.0.4370.26'
for f in nuget.glob('*'):
    if f.is_file() and ('license' in f.name.lower() or 'notice' in f.name.lower()):
        files['licenses/webview2/' + f.name] = f
notes = r / 'gui/Assets/THIRD-PARTY.txt'
notes.write_text('shadcn/ui: MIT, copyright 2023 shadcn. Components from https://ui.shadcn.com/r/styles/new-york-v4/ .\nUnreal Engine SVG source: https://github.com/devicons/devicon/blob/master/icons/unrealengine/unrealengine-original.svg . Unreal Engine is a trademark of Epic Games; this is an independent tool, not an Epic product.\nReact and dependency notices: npm/. WebView2 SDK license: webview2/. WebView2 runtime is a system dependency.\n', encoding='utf-8')
files['licenses/THIRD-PARTY.txt'] = notes
with zipfile.ZipFile(r / 'payload.zip', 'w', zipfile.ZIP_DEFLATED) as z:
    for name, f in sorted(files.items()):
        z.writestr(name, f.read_bytes())
print(json.dumps({'payload_files': len(files), 'payload_bytes': (r / 'payload.zip').stat().st_size, 'engine_sha256': hashlib.sha256(engine.read_bytes()).hexdigest()}))
