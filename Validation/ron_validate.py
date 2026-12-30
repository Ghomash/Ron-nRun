from pathlib import Path
import math, json, re
from PIL import Image
from tree_sitter import Language,Parser
import tree_sitter_c_sharp
p=Parser(Language(tree_sitter_c_sharp.language()))
scripts=list(Path('Assets/Scritps').rglob('*.cs'))
assert all(not p.parse(f.read_bytes()).root_node.has_error for f in scripts)
print(f'PASS C# syntax parse: {len(scripts)} scripts (not a Unity compilation)')
metadata={}
for f in Path('Assets').rglob('*.meta'):
 # only check newly assigned GUIDs against all files
 m=re.search(r'^guid: ([a-f0-9]{32})',f.read_text(errors='ignore'),re.M)
 if m:metadata.setdefault(m.group(1),[]).append(f)
newfiles=list(Path('Assets/Resources/UiArt').glob('Racing*.png.meta'))+list(Path('Assets/Resources/UiArt').glob('Popup*.png.meta'))+[Path('Assets/Scritps/Car/TaxiTraffic.cs.meta'),Path('Assets/Scritps/Car/VehicleLightAnimator.cs.meta'),Path('Assets/Scritps/Juice/RacingArt.cs.meta')]
for f in newfiles:
 g=re.search(r'^guid: ([a-f0-9]{32})',f.read_text(),re.M)[1];assert len(metadata[g])==1
print('PASS all new Unity GUIDs are unique')
scene=Path('Assets/Scenes/MainLevel.unity').read_text()
assert 'c9777685a98bf5e4d93fdee36c8bd9ce' in scene and 'd2fd7340d9484254594ab08cf8181464' in scene
assert len(metadata['c9777685a98bf5e4d93fdee36c8bd9ce'])==1 and len(metadata['d2fd7340d9484254594ab08cf8181464'])==1
assert '195951958' not in Path('Assets/Prefabs/Police.prefab').read_text()
print('PASS taxi sprite links and police prefab removed-joint references')
data=json.loads((Path('Assets/Resources/UiArt/AtlasRegions.json')).read_text())
count=0
for name,atlas in data.items():
 im=Image.open(Path('Assets/Resources/UiArt')/(name+'.png'));assert im.size==(atlas['width'],atlas['height']) and im.mode=='RGBA'
 for key,r in atlas['rectangles'].items():
  assert r['x']>=0 and r['y']>=0 and r['x']+r['width']<=im.width and r['y']+r['height']<=im.height
  count+=1
print(f'PASS all {count} atlas regions lie within seven intact RGBA textures')
def eligible(turn,offset,slip,forward,latched=False):
 return abs(turn)>=(5 if latched else 9) and offset*math.copysign(1,turn)>=.65 and forward>.35 and (20 if latched else 26)<=slip*math.copysign(1,turn)<=(82 if latched else 72)
assert eligible(40,1.3,36,.9) and eligible(-40,-1.3,-36,.9)
assert not eligible(40,-1.3,36,.9) and not eligible(-40,1.3,-36,.9)
assert not eligible(0,1.3,36,.9) and not eligible(40,1.3,-36,.9) and not eligible(40,1.3,36,-.9)
print('PASS left/right outer drift vs inner, straight, wrong yaw and reverse cases')
# Numerical gap control, same straight-lane equations as Police.cs.
dt=.02
for target in [5,7.4,9.8]:
 gap=target;police_v=8;min_gap=gap;max_error=0
 for i in range(500):
  t=i*dt
  player_v=8+1.5*math.sin(t*1.6)
  error=gap-target
  if abs(error)<.15:error=0
  desired=min(16,max(0,player_v+1.65*error))
  guard=target-.35
  desired=min(desired,player_v+math.sqrt(72*max(0,gap-guard)))
  if gap<guard:desired=min(desired,max(0,player_v-2))
  rate=36 if desired<police_v else 20
  police_v+=max(-rate*dt,min(rate*dt,desired-police_v))
  gap+=(player_v-police_v)*dt
  max_error=max(max_error,abs(gap-target))
  min_gap=min(min_gap,gap)
 assert min_gap>target-.6 and max_error<.6
print('PASS clean chase gap holds for three convoy slots under varying speed (simplified model)')
# Check intercept closure and merge, as opposed to auto-losing on a pothole.
gap=5;pv=8;cv=8;lat=0;contact=False
for i in range(225):
 pv=4.4 if i<58 else 8
 target=-1.65;speed=min(13.2,max(0,pv+1.65*(gap-target)))
 if gap<-.5:speed=min(speed,max(0,pv-1.1))
 cv+=max(-36*dt,min(20*dt,speed-cv));gap+=(pv-cv)*dt
 u=max(0,min(1,(.65-gap)/2.15));blend=u*u*(3-2*u)
 desired_lat=1.25*(1-blend)
 lat+=max(-3.2,min(3.2,(desired_lat-lat)*3))*dt
 if abs(gap)<1.5 and abs(lat)<.85:contact=True;break
assert contact
print(f'PASS simplified lead interception reaches contact envelope after {i*dt:.2f}s')

from collections import Counter
art=Path('Assets/Scritps/Juice/RacingArt.cs').read_text()
ui=Path('Assets/Scritps/Juice/GameUi.cs').read_text()
cases=re.findall(r'case "(popup_[^"]+)": sprite = Slice',art)
assert len(cases)==31 and len(set(cases))==31
assert all('"'+key+'"' in ui for key in cases)
print("PASS 31 popup graphic keys referenced in GameUi")
