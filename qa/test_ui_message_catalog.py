"""Check owned fixed diagnostics have a Chinese/English catalog entry."""
from pathlib import Path
import json,re
ROOT=Path(__file__).resolve().parents[1]
messages=json.loads((ROOT/'web/src/locales/messages.json').read_text(encoding='utf-8-sig'))
english=json.loads((ROOT/'web/src/locales/en.json').read_text(encoding='utf-8-sig'))
known=set(messages)|set(english.values());missing=[]
for path in (ROOT/'gui').rglob('*.cs'):
    if path.name.endswith('Smoke.cs') or any(p in path.parts for p in ['obj','bin']):continue
    for match in re.finditer(r'throw new (?:IOException|ArgumentException|InvalidDataException|FormatException|NotSupportedException)\("((?:\\.|[^"\\])+)"',path.read_text(encoding='utf-8-sig')):
        text=match[1]
        if re.search('[\u4e00-\u9fff]',text) or text in known or text.startswith('Usage:') or text=='PAK v':continue
        missing.append((path.name,text))
if missing:
    for file,text in missing:print(file+': '+text)
    raise SystemExit(1)
print('Owned fixed diagnostic catalog coverage is complete.')
