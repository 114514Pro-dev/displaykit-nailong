"""Compile the supplied PNG to native DisplayKit rectangle geometry."""
import cv2, numpy as np, heapq, struct, subprocess
from pathlib import Path

image = cv2.imread("uploaded.png")[:,:,::-1].astype(np.float64)
h,w,_ = image.shape
def integral(a):
    return np.pad(a.cumsum(0).cumsum(1), ((1,0),(1,0),(0,0)))
s = integral(image)
sq = integral(image**2)
def area(i,x,y,r,b):
    return i[b,r]+i[y,x]-i[b,x]-i[y,r]
queue = []
def add(x,y,r,b):
    n=(r-x)*(b-y)
    v=area(s,x,y,r,b)
    error=np.sum(area(sq,x,y,r,b)-v*v/n)
    heapq.heappush(queue,(-error,(x,y,r,b)))
add(0,0,w,h)
while len(queue)<3400:
    _,(x,y,r,b)=heapq.heappop(queue)
    v=area(s,x,y,r,b)
    n=(r-x)*(b-y)
    def best(vertical):
        k=np.arange(x+1,r) if vertical else np.arange(y+1,b)
        if not len(k): return (-1,0)
        a=area(s,x,y,k,b) if vertical else area(s,x,y,r,k)
        counts=((k-x)*(b-y) if vertical else (k-y)*(r-x))[:,None]
        gains=np.sum((a-v*counts/n)**2*n/(counts*(n-counts)),axis=1)
        j=gains.argmax()
        return gains[j],int(k[j])
    gx,ix=best(True)
    gy,iy=best(False)
    if gx>gy:
        add(x,y,ix,b)
        add(ix,y,r,b)
    else:
        add(x,y,r,iy)
        add(x,iy,r,b)
with open("tiles.bin","wb") as out:
    for _,(x,y,r,b) in sorted(queue):
        rgb=np.rint(area(s,x,y,r,b)/((r-x)*(b-y))).astype(int)
        if rgb.min()<252:
            out.write(struct.pack("<hhhhBBB",x-w//2,y-h//2,r-x,b-y,*rgb))
print(Path("tiles.bin").stat().st_size//11,"tiles")
subprocess.run(["ffmpeg","-loglevel","error","-y","-ss","0.805","-i","laugh.wav","-t","3.9","-af","afade=t=in:d=0.02,afade=t=out:st=3.67:d=0.23","-ar","48000","-ac","1","-f","s16le","laugh.pcm"],check=True)
