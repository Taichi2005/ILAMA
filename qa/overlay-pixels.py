"""Quantify white-header bleed in synthetic ILAMA overlay test screenshots.

Pass only screenshots of the isolated, fabricated overlay fixture, never screenshots
with real sites, accounts or user data. No image is saved or displayed.
Example: python qa/overlay-pixels.py --legacy qa-overlay-legacy.png --fixed qa-overlay-fixed.png --top 30 --bottom 115
"""
import argparse, json, struct, zlib
from pathlib import Path

def png_rgb(data):
    if data[:8]!=b'\x89PNG\r\n\x1a\n':
        raise ValueError('PNG only')
    p=8;parts=[]
    while p<len(data):
        size,kind=struct.unpack_from('>I4s',data,p)
        body=data[p+8:p+8+size]
        crc=struct.unpack_from('>I',data,p+8+size)[0]
        if zlib.crc32(kind+body)!=crc:raise ValueError('PNG CRC')
        if kind==b'IHDR':
            w,h,depth,ctype,comp,fil,inter=struct.unpack('>IIBBBBB',body)
        elif kind==b'IDAT':parts.append(body)
        p+=12+size
        if kind==b'IEND':break
    if depth!=8 or inter!=0 or ctype not in (2,6):raise ValueError('non-interlaced 8-bit RGB/RGBA only')
    bpp=3 if ctype==2 else 4
    if w>12000 or h>12000 or w*h>40_000_000:raise ValueError('PNG dimensions')
    raw=zlib.decompress(b''.join(parts));stride=w*bpp
    if len(raw)!=h*(stride+1):raise ValueError('PNG row count')
    prior=bytearray(stride);rows=[];o=0
    def paeth(a,b,c):
        p=a+b-c;pa=abs(p-a);pb=abs(p-b);pc=abs(p-c)
        return a if pa<=pb and pa<=pc else b if pb<=pc else c
    for y in range(h):
        mode=raw[o];o+=1;row=bytearray(raw[o:o+stride]);o+=stride
        if mode>4:raise ValueError('PNG filter')
        for i in range(stride):
            a=row[i-bpp] if i>=bpp else 0;b=prior[i];c=prior[i-bpp] if i>=bpp else 0
            v=0 if mode==0 else a if mode==1 else b if mode==2 else (a+b)//2 if mode==3 else paeth(a,b,c)
            row[i]=(row[i]+v)&255
        rows.append(row);prior=row
    return w,h,bpp,rows
def metrics(data,top,bottom,left=0,right=None):
    w,h,bpp,rows=png_rgb(data)
    right=w if right is None else right
    if not (0<=top<bottom<=h and 0<=left<right<=w):raise ValueError('pixel region outside screenshot')
    bright=0;maxrun=0;large_rows=0;rowstats=[]
    for y in range(top,bottom):
        run=0;long=0;count=0
        r=rows[y]
        for x in range(left,right):
            rgb=r[x*bpp:x*bpp+3]
            white=min(rgb)>=240 and max(rgb)-min(rgb)<=15
            if white:
                bright+=1;count+=1;run+=1;long=max(long,run)
            else:run=0
        maxrun=max(maxrun,long)
        if long>=max(16,(right-left)//10):large_rows+=1
        rowstats.append((y,count,long))
    n=(bottom-top)*(right-left)
    return {'width':w,'height':h,'roi':[left,top,right,bottom],'nearWhitePixels':bright,
            'nearWhiteFraction':round(bright/n,6),'longestWhiteRun':maxrun,'rowsWithBroadWhiteRun':large_rows,
            'worstRows':sorted(rowstats,key=lambda r:-r[2])[:5]}
def fake_png(width,height,color):
    def chunk(k,b):return struct.pack('>I4s',len(b),k)+b+struct.pack('>I',zlib.crc32(k+b))
    hdr=struct.pack('>IIBBBBB',width,height,8,2,0,0,0)
    raw=(b'\0'+bytes(color)*width)*height
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',hdr)+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b'')
def main():
    p=argparse.ArgumentParser();p.add_argument('--legacy',type=Path);p.add_argument('--fixed',type=Path)
    p.add_argument('--top',type=int,default=30);p.add_argument('--bottom',type=int,default=115)
    p.add_argument('--left',type=int,default=0);p.add_argument('--right',type=int)
    p.add_argument('--self-test',action='store_true');a=p.parse_args()
    if a.self_test:
        x=metrics(fake_png(10,5,(255,255,255)),0,5);y=metrics(fake_png(10,5,(19,20,26)),0,5)
        assert x['nearWhitePixels']==50 and x['longestWhiteRun']==10 and y['nearWhitePixels']==0
        print('SYNTHETIC PIXEL METRICS SELFTEST PASS');return
    if a.legacy is None or a.fixed is None:p.error('specify two synthetic fixture PNGs')
    for name,path in [('legacy',a.legacy),('fixed',a.fixed)]:
        out=metrics(path.read_bytes(),a.top,a.bottom,a.left,a.right)
        print(name,json.dumps(out))
        if name=='legacy':old=out
        else:new=out
    assert old['nearWhiteFraction']>0.05 and old['longestWhiteRun']>=20,'legacy bright band not reproduced'
    assert new['nearWhiteFraction']<0.03 and new['rowsWithBroadWhiteRun']==0,'bright band persists after fix'
    print('SYNTHETIC WHITE HEADER BLEED REGRESSION PASS')
if __name__=='__main__':main()
