"""Exercise bilingual diagnostics and retained logs through the shipped UI."""
import argparse,json,subprocess,tempfile
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--exe',required=True);p.add_argument('--artifacts',required=True);a=p.parse_args()
base=Path(a.artifacts).resolve();base.mkdir(parents=True,exist_ok=True);root=Path(tempfile.mkdtemp(prefix='ui-messages-',dir=base));settings=root/'settings.json';settings.write_text('{}',encoding='utf-8');output=root/'ui'
subprocess.run(['python',str(Path(__file__).with_name('test_ui_message_catalog.py'))],check=True)
run=subprocess.run([str(Path(a.exe).resolve()),'--smoke-ui-messages',str(settings),str(output)],capture_output=True,timeout=120)
if run.returncode:
    error=Path(str(output)+'.ui-messages-error.txt');raise RuntimeError(error.read_text(encoding='utf-8') if error.exists() else run.stderr.decode('utf-8','replace'))
result=json.loads(Path(str(output)+'.ui-messages.json').read_text(encoding='utf-8'))
assert result['success'] and result['checks']>=28 and result['navigationOrder'] and result['retainedLogs']
print('Bilingual page diagnostics, retained logs and navigation passed.')
