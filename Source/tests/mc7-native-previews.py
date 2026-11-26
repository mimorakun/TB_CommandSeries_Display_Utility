from pathlib import Path
import hashlib,json,re,sys,zlib,xml.etree.ElementTree as ET
source=Path(__file__).resolve().parents[1]
swarm=Path(sys.argv[1]) if len(sys.argv)>1 else Path('C:/Program Files/Turtle Beach Swarm II')
text=(source/'DisplayPreviewManifest.cs').read_text(encoding='utf-8-sig')
checks=[]
for widget in (21,102):
 pattern=r'\{"MC7:'+str(widget)+r'",new PreviewResource\("([^"]+)",(\d+),(\d+),(true|false),"([^"]+)"\)\}'
 m=re.search(pattern,text);assert m,'Missing MC7:'+str(widget)
 module,offset,length,compressed,extension=m.groups();content=(swarm/module).read_bytes()
 expected=re.search(r'\{'+re.escape(json.dumps(module))+r',"([a-f0-9]{64})"\}',text).group(1)
 assert hashlib.sha256(content).hexdigest()==expected,'Installed resource version differs'
 data=content[int(offset):int(offset)+int(length)]
 if compressed=='true':data=zlib.decompress(data[4:])
 assert len(data)<1024*1024 and b'<!DOCTYPE' not in data.upper()
 svg=ET.fromstring(data);assert svg.tag=='{http://www.w3.org/2000/svg}svg'
 assert any(e.tag.endswith('path') for e in svg.iter()),'Artwork has no paths'
 assert all(e.tag.rsplit('}',1)[-1] not in ('script','image','foreignObject') for e in svg.iter())
 checks.append(dict(Device='MC7',Widget=widget,ModuleHashMatched=True,ValidSvg=True,ViewBox=svg.attrib['viewBox'],AssetBytes=len(data)))
print(json.dumps(dict(Passed=True,HardwareIo=False,ExecutablesStarted=0,Checks=checks)))
