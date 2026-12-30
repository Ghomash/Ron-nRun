import re, pathlib, numpy as np, math
from bisect import bisect_right
from itertools import product
def read_path(f):
 s=f.read_text(); pts={}
 for i,a,v in re.findall(r'propertyPath: m_Positions.Array.data\[(\d+)\]\.([xy])\n\s+value: ([-.\deE]+)',s):
  pts.setdefault(int(i),{})[a]=float(v)
 if not pts:
  pts={i:dict(x=float(x),y=float(y)) for i,(x,y) in enumerate(re.findall(r'- {x: ([-.\deE]+), y: ([-.\deE]+), z: [-.\deE]+}',s[s.find('m_Positions:'):]))}
 return np.array([(p.get('x',0),p.get('y',0)) for i,p in sorted(pts.items())])
paths=[read_path(f) for f in sorted(pathlib.Path('Assets/Prefabs/Roads/RoadPath').glob('*.prefab'))]
def unit(v):
 n=np.linalg.norm(v)
 return v/n if n>1e-8 else np.array([0.,1.])
def right(v):return np.array([v[1],-v[0]])
def rot(v,a):
 a=math.radians(a); c=math.cos(a);s=math.sin(a);return np.array([c*v[0]-s*v[1],s*v[0]+c*v[1]])
def signed(a,b):return math.degrees(math.atan2(a[0]*b[1]-a[1]*b[0], np.dot(a,b)))
def smooth(x):x=np.clip(x,0,1);return x*x*(3-2*x)
class Track:
 def __init__(self,p):
  self.p=p;self.d=np.diff(p,axis=0);self.len=np.linalg.norm(self.d,axis=1);self.arc=np.r_[0,np.cumsum(self.len)]
 def at(self,x):
  x=np.clip(x,0,self.arc[-1]); i=min(len(self.d)-1,bisect_right(self.arc,x)-1)
  return self.p[i]+self.d[i]*(x-self.arc[i])/max(self.len[i],1e-8)
 def tangent(self,x): return unit(self.at(x+.45)-self.at(x-.45))
 def frame(self,x):return self.at(x), self.tangent(x), signed(self.tangent(x-2),self.tangent(x+2))
 def nearest(self,pos,hint,window=8):
  t=np.sum((pos-self.p[:-1])*self.d,axis=1)/np.maximum(self.len**2,1e-9)
  mn=np.clip((hint-window-self.arc[:-1])/np.maximum(self.len,1e-8),0,1);mx=np.clip((hint+window-self.arc[:-1])/np.maximum(self.len,1e-8),0,1)
  t=np.clip(t,mn,mx);d=np.sum((self.p[:-1]+t[:,None]*self.d-pos)**2,axis=1)
  d[(self.arc[1:]<hint-window)|(self.arc[:-1]>hint+window)]=np.inf
  i=np.argmin(d);return self.arc[i]+t[i]*self.len[i]
def track_for(typ,mirror):
 p=paths[typ].copy(); p[:,0]*=mirror; p-=p[0]; start=unit(p[1]-p[0]); end=unit(p[-1]-p[-2])
 before=np.array([p[0]-start*i for i in np.arange(25,.01,-.25)])
 after=np.array([p[-1]+end*i for i in np.arange(.25,65,.25)])
 return Track(np.vstack([before,p,after]))

def simulate_handoff(tr,arc,lat,ang,typ):
 c,t,_=tr.frame(arc);pos=c+right(t)*lat;v=rot(t,ang)*8;sign=0;worst=abs(lat);heading=rot(t, -ang*0.4);yaw=0.
 for i in range(600):
  dt=.02; el=(i+1)*dt; rem=max(0,3-i*dt)
  arc=tr.nearest(pos,arc);c,t,turn=tr.frame(arc);_,_,ahead=tr.frame(arc+2)
  lateral=np.dot(pos-c,right(t)); curvature=max(abs(turn),abs(ahead))*math.pi/180/4
  speed=min(14,math.sqrt(24/max(curvature,.01)));speed=min(8*.78,speed)+(speed-min(8*.78,speed))*smooth(rem/.65)
  if not sign: sign=np.sign(turn if abs(turn)>=5 else ahead if abs(ahead)>=5 else lateral if abs(lateral)>.15 else 1)
  envelope=(1-smooth(el/.9))*smooth(el/.15)
  cross=np.clip(-lateral*3.2+sign*envelope*.8,-5,5)
  desired=tr.tangent(arc+np.clip(speed/10,.3,1.3))*speed+right(t)*cross
  clear=all(abs(signed(t,tr.tangent(arc+d)))<=6 for d in np.arange(0,5.201,.65))
  if typ==4 and arc < 25+sum(np.linalg.norm(np.diff(paths[4],axis=0),axis=1)) and arc+5.2>=25:clear=False
  straight_len=sum(np.linalg.norm(np.diff(paths[0],axis=0),axis=1))
  after_start=25+sum(np.linalg.norm(np.diff(paths[typ],axis=0),axis=1))
  before_piece=arc<25 and arc % straight_len<=2.2
  current_piece=typ==0 and 25<=arc<after_start and arc-25<=2.2
  after_piece=arc>=after_start and (arc-after_start)%straight_len<=2.2
  clear=clear and (before_piece or current_piece or after_piece)
  if rem==0 and clear and abs(lateral)<=.38 and abs(signed(heading,t))<=9 and abs(signed(v,t))<=9 and np.linalg.norm(v)<=8*.78*1.12:
   return el,abs(lateral),worst,arc
  acc=(desired-v)*7+v*.1
  n=np.linalg.norm(acc);acc*=min(1,32/max(n,1e-8));v=(v+acc*dt)/(1+.1*dt);pos+=v*dt
  nose=rot(unit(desired),sign*23*envelope)
  target_rate=np.clip(signed(heading,nose)*9,-300,300)
  yaw+=np.clip(target_rate-yaw,-1100*dt,1100*dt);heading=rot(heading,yaw*dt)
  worst=max(worst,abs(lateral))
 return None
results=[]
for typ,mirror,lat,ang in product(range(5),(1,-1),(-1.25,0,1.25),(-25,25)):
 tr=track_for(typ,mirror)
 for arc in (24.,30.,34.):
  r=simulate_handoff(tr,arc,lat,ang,typ);results.append(r)
print('cases',len(results),'release failures',sum(r is None for r in results))
valid=[r for r in results if r]
print('handoff secs range',round(min(r[0] for r in valid),2),round(max(r[0] for r in valid),2),'max handoff lateral error',round(max(r[1] for r in valid),3),'max path offset',round(max(r[2] for r in valid),3))
assert len(valid)==len(results)
