from pathlib import Path
import json,re,sys,struct,xml.etree.ElementTree as ET
source=Path(__file__).resolve().parents[1];build=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else source.parent/'Build';modules=json.loads((source/'modules.json').read_text(encoding='utf8'))
# Validate that every compiled source has exactly one owner and all static dependencies point backwards.
seen=set();owners={}
for name,m in modules.items():
 assert set(m['Depends'])<=seen,(name,m['Depends'])
 for filename in m['Sources']:
  assert filename not in owners,filename;assert (source/filename).is_file();owners[filename]=name
 seen.add(name)
expected={p.name for p in source.glob('*.cs')}-{'AssemblyAccess.cs','Launcher.cs','CpuTemperatureEntry.cs','IconHotkeys.cs'}
assert set(owners)==expected,(expected-set(owners),set(owners)-expected)
# The libraries may contain image resources but must not be used as a helper executable.
self_sites=0
for p in source.glob('*.cs'):
 text=p.read_text(encoding='utf-8-sig');assert 'GetExecutingAssembly().Location' not in text,p.name
 self_sites+=text.count('HostProcess.ExecutablePath')
assert self_sites>=8
browser=(source/'BrowserServer.cs').read_text(encoding='utf8');assert browser.count('typeof(WebAssetsMarker).Assembly.GetManifestResourceStream')==3
for filename in ['DisplayDesk.exe.config','DeviceDesk-CPU-Host.exe.config']:
 doc=ET.parse(source/filename);assert doc.find('.//{urn:schemas-microsoft-com:asm.v1}probing').attrib['privatePath']=='lib'
# Inspect file format and embedded resources without loading or executing any assembly.
def resource_block(data):
 pe=struct.unpack_from('<I',data,0x3c)[0];assert data[pe:pe+4]==b'PE\0\0'
 count=struct.unpack_from('<H',data,pe+6)[0];optional=pe+24;optional_size=struct.unpack_from('<H',data,pe+20)[0];assert struct.unpack_from('<H',data,optional)[0]==0x20b
 sections=optional+optional_size
 def offset(rva):
  for i in range(count):
   virtual_size,address,size,pointer=struct.unpack_from('<IIII',data,sections+40*i+8)
   if address<=rva<address+max(virtual_size,size):return pointer+rva-address
  raise AssertionError('RVA out of range')
 clr=struct.unpack_from('<I',data,optional+112+14*8)[0];assert clr
 rva,size=struct.unpack_from('<II',data,offset(clr)+24)
 return data[offset(rva):offset(rva)+size] if rva else bytes()
results=[]
for name,m in modules.items():
 p=build/'lib'/(name+'.dll');data=p.read_bytes();resources=resource_block(data)
 for item in m['Resources']:assert (source/item['Path']).read_bytes() in resources,(name,item['Path'])
 results.append(dict(Name=name+'.dll',Bytes=len(data),Sources=len(m['Sources']),EmbeddedResources=len(m['Resources'])))
launcher=(build/'DisplayDesk.exe').read_bytes();assert len(launcher)<16384
assert b'Web.app.js' not in launcher
# All dependencies needed at startup must be present beside the launcher or in its standard lib probe directory.
for filename in ['WebView2Loader.dll','DisplayDesk.exe.config','DeviceDesk-CPU-Host.exe.config','DeviceDesk-CPU-Host.exe']:assert (build/filename).is_file()
for filename in ['Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll']:assert (build/'lib'/filename).is_file()
report=dict(Passed=True,ModuleCount=len(modules),Modules=results,LauncherBytes=len(launcher),UniqueSourceOwnership=True,StaticDependencyGraphAcyclic=True,WorkerLauncherPathSites=self_sites,WebResourcesReadFromAssetLibrary=True,AllEmbeddedResourcesMatch=True,StandardClrLibraryProbeConfigured=True,ApplicationExecuted=False,HardwareIo=False,AntivirusClearance=False)
print(json.dumps(report))
