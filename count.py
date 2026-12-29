import sys; sys.path.insert(0,'/home/claude/w-autos/tools/assets'); sys.argv=['x']
import vehicles as v, collections, time
from modeling import reset
import vehicle_parts as vp
for name in (sys.argv[1:] or ['car_compact']):
    reset(); t=time.time(); m=v.VEHICLES[name][0]()
    c=collections.Counter()
    for p in m.parts: c[p[3]]+=len(p[1])
    print(name,m.count(),round(time.time()-t,1),c.most_common())
    big=sorted(((len(p[1]),p[3]) for p in m.parts),reverse=True)[:24]; print(big)
    for a,b,k in m.copies: print('wheel',sum(len(p[1]) for p in m.parts[a:b]),[(len(p[1]),p[3]) for p in m.parts[a:b]],len(k))
