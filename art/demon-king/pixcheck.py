"""도트 후처리 검사: Assets/Resources/Art 아래 그림의 반투명 가장자리, 색 수, 떠도는 점.
사용: cd unity/DemonKing/Assets/Resources/Art && python art/demon-king/pixcheck.py
"""
import sys,glob,os
from PIL import Image
rows=[]
for f in sorted(glob.glob('**/*.png',recursive=True)):
    im=Image.open(f).convert('RGBA'); w,h=im.size; px=list(im.getdata())
    op=[p for p in px if p[3]>0]
    semi=sum(1 for p in op if p[3]<250)
    cols=len(set(p[:3] for p in op if p[3]>=250))
    # stray: opaque pixel with no opaque 4-neighbour
    a=im.split()[3].load(); stray=0
    for y in range(h):
        for x in range(w):
            if a[x,y]>=128:
                n=sum(1 for dx,dy in((1,0),(-1,0),(0,1),(0,-1)) if 0<=x+dx<w and 0<=y+dy<h and a[x+dx,y+dy]>=128)
                if n==0: stray+=1
    rows.append((f,w,h,len(op),semi,cols,stray))
for d in sorted(set(r[0].split('/')[0] for r in rows)):
    rs=[r for r in rows if r[0].split('/')[0]==d]
    print(f"{d:8} n={len(rs):3} semi%max={max((r[4]/max(1,r[3])*100) for r in rs):5.1f} colors avg={sum(r[5] for r in rs)//len(rs)} max={max(r[5] for r in rs)} stray total={sum(r[6] for r in rs)}")
print("--- worst semi-transparent")
for r in sorted(rows,key=lambda r:-r[4]/max(1,r[3]))[:12]: print(r[0],r[1],r[2],f"semi {r[4]}/{r[3]}",'cols',r[5],'stray',r[6])
print("--- most strays")
for r in sorted(rows,key=lambda r:-r[6])[:8]: print(r[0],'stray',r[6])
