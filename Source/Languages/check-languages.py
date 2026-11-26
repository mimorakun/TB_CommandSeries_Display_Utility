from pathlib import Path
import json,re,sys
root=Path(__file__).resolve().parent
codes=['ja','en','ko','zh-Hans','zh-Hant','de','fr','it','es']
base=json.loads((root/'ja.json').read_text(encoding='utf-8-sig'))['messages'];report={};errors=[]
tokens=lambda value:sorted(re.findall(r'\{[a-zA-Z][a-zA-Z0-9_]*\}',value))
for code in codes:
 try:
  doc=json.loads((root/(code+'.json')).read_text(encoding='utf-8-sig'))
  assert doc.get('schemaVersion')==1 and doc.get('locale')==code,'Wrong schemaVersion or locale'
  messages=doc['messages'];assert isinstance(messages,dict),'messages must be an object'
  assert set(messages)==set(base),'Source keys differ from ja.json'
  for key,value in messages.items():
   assert isinstance(value,str),'Non-text translation: '+key
   assert not value or tokens(key)==tokens(value),'Placeholder mismatch: '+key
  missing=[key for key,value in messages.items() if not value.strip()]
  report[code]=dict(translated=len(messages)-len(missing),total=len(messages),missing=len(missing))
  if '--strict' in sys.argv and missing:errors.append(code+': untranslated entries remain')
 except (OSError,ValueError,AssertionError,KeyError) as error:errors.append(code+': '+str(error))
print(json.dumps(dict(Passed=not errors,Languages=report,Errors=errors),ensure_ascii=True,indent=2))
raise SystemExit(bool(errors))
