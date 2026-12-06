#!/usr/bin/env python3
"""Reproducible artistic body maps for Solar Wanderer.

These are NOT survey-accurate maps. Seeds and palette choices encode known
surface characteristics; replace with licensed mission data when available.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

# Resolve relative to this archived script: ArtSource/Bodies -> project root.
OUT = Path(__file__).resolve().parents[2] / 'Assets/SolarWanderer/Resources/Generated'
W, H = 1024, 512


def rng_for(seed):
    return np.random.default_rng(seed)


def field(w, h, rng, cells, octaves=4):
    """Seamless horizontal value noise, clamped at poles by UV mapping."""
    result = np.zeros((h, w), np.float32)
    amp_total = 0.0
    for octave in range(octaves):
        cx = cells * (2 ** octave)
        cy = max(2, cx // 2)
        grid = rng.random((cy + 1, cx), dtype=np.float32)
        # periodic x
        x = np.linspace(0, cx, w, endpoint=False, dtype=np.float32)
        y = np.linspace(0, cy, h, endpoint=False, dtype=np.float32)
        xi = np.floor(x).astype(np.int32)
        yi = np.floor(y).astype(np.int32)
        xf = x - xi
        yf = y - yi
        xf = xf * xf * (3 - 2 * xf)
        yf = yf * yf * (3 - 2 * yf)
        x0 = xi % cx
        x1 = (x0 + 1) % cx
        y0 = np.minimum(yi, cy - 1)
        y1 = np.minimum(yi + 1, cy)
        rows = []
        for yy in range(h):
            a = grid[y0[yy], x0] * (1 - xf) + grid[y0[yy], x1] * xf
            b = grid[y1[yy], x0] * (1 - xf) + grid[y1[yy], x1] * xf
            rows.append(a * (1 - yf[yy]) + b * yf[yy])
        amp = 0.55 ** octave
        result += np.asarray(rows, np.float32) * amp
        amp_total += amp
    return result / amp_total


def save_rgb(name, rgb):
    arr = np.clip(rgb, 0, 255).astype(np.uint8)
    Image.fromarray(arr, 'RGB').save(OUT / f'{name}_albedo.jpg', quality=91)


def palette_noise(name, seed, dark, light, cells=8, bands=0.0):
    rng = rng_for(seed)
    n = field(W, H, rng, cells, 5)
    yy = np.linspace(0, 1, H, dtype=np.float32)[:, None]
    if bands:
        wave = np.sin(yy * np.pi * 2 * 12 + n * 2.2) * 0.5 + 0.5
        n = n * (1 - bands) + wave * bands
    t = np.clip((n - 0.18) / 0.7, 0, 1)[..., None]
    d = np.asarray(dark, np.float32)
    l = np.asarray(light, np.float32)
    rgb = d[None, None, :] * (1 - t) + l[None, None, :] * t
    save_rgb(name, np.broadcast_to(rgb, (H, W, 3)))
    return n


def io():
    n = palette_noise('io', 101, (105, 70, 28), (244, 218, 105), 12, .12)
    rng = rng_for(102)
    im = Image.open(OUT / 'io_albedo.jpg').convert('RGB')
    d = ImageDraw.Draw(im, 'RGBA')
    # Dark volcanic calderas and a few low-frequency sulfur/red deposits.
    for i in range(95):
        x, y = int(rng.integers(0, W)), int(rng.integers(35, H - 35))
        r = int(rng.integers(3, 22))
        col = (48 + int(rng.integers(0, 35)), 35, 24, 210)
        d.ellipse((x-r, y-r*0.65, x+r, y+r*0.65), fill=col)
        if x < r: d.ellipse((x+W-r, y-r*.65, x+W+r, y+r*.65), fill=col)
        if x > W-r: d.ellipse((x-W-r, y-r*.65, x-W+r, y+r*.65), fill=col)
    for i in range(28):
        x, y = int(rng.integers(0, W)), int(rng.integers(40, H-40))
        r = int(rng.integers(12, 42))
        d.ellipse((x-r, y-r*.45, x+r, y+r*.45), fill=(177, 70, 32, 55))
    im.save(OUT / 'io_albedo.jpg', quality=92)


def europa():
    n = palette_noise('europa', 201, (151, 164, 172), (241, 241, 226), 10, .06)
    rng = rng_for(202)
    im = Image.open(OUT / 'europa_albedo.jpg').convert('RGB')
    d = ImageDraw.Draw(im, 'RGBA')
    # Long, sparse reddish lineae; wrapped copies avoid a visible seam.
    for i in range(105):
        x = float(rng.uniform(0, W)); y = float(rng.uniform(20, H-20))
        length = float(rng.uniform(80, 430)); slope = float(rng.uniform(-.45, .45))
        width = int(rng.integers(1, 4))
        pts=[]
        for k in range(18):
            xx=x + length*k/17
            yy=y + slope*length*k/17 + np.sin(k*.8+i)*5
            pts.append((xx, yy))
        color=(139+int(rng.integers(0,40)), 76, 58, int(rng.integers(65,145)))
        for shift in (-W, 0, W):
            d.line([(xx+shift, yy) for xx,yy in pts], fill=color, width=width)
    im = im.filter(ImageFilter.GaussianBlur(.35))
    im.save(OUT / 'europa_albedo.jpg', quality=92)


def ganymede():
    n = palette_noise('ganymede', 301, (68, 65, 61), (169, 166, 153), 9, .05)
    rng = rng_for(302)
    im = Image.open(OUT/'ganymede_albedo.jpg').convert('RGB')
    d=ImageDraw.Draw(im,'RGBA')
    for i in range(36):
        x=int(rng.integers(0,W)); y=int(rng.integers(30,H-30)); w=int(rng.integers(35,160)); h=int(rng.integers(8,38))
        d.rounded_rectangle((x-w//2,y-h//2,x+w//2,y+h//2), radius=h//2, fill=(183,181,169,38))
    im.save(OUT/'ganymede_albedo.jpg', quality=91)


def callisto():
    palette_noise('callisto', 401, (43, 40, 37), (111, 103, 91), 11, .03)
    rng=np.random.default_rng(402)
    im=Image.open(OUT/'callisto_albedo.jpg').convert('RGB'); d=ImageDraw.Draw(im,'RGBA')
    for i in range(230):
        x=int(rng.integers(0,W)); y=int(rng.integers(20,H-20)); r=int(rng.integers(2,15))
        d.ellipse((x-r,y-r,x+r,y+r), outline=(176,166,146,55), width=1)
        d.ellipse((x-r*.45,y-r*.45,x+r*.45,y+r*.45), fill=(32,30,28,50))
    im.save(OUT/'callisto_albedo.jpg', quality=91)


def titan():
    yy=np.linspace(0,1,H,dtype=np.float32)[:,None]
    rng=rng_for(501); n=field(W,H,rng,7,5)
    wave=np.sin(yy*np.pi*14+n*2.4)*.5+.5
    t=np.clip(n*.55+wave*.25+.1,0,1)[...,None]
    dark=np.array((142,83,34),np.float32); light=np.array((235,181,91),np.float32)
    rgb=dark[None,None,:]*(1-t)+light[None,None,:]*t
    save_rgb('titan',np.broadcast_to(rgb,(H,W,3)))


def triton():
    n=palette_noise('triton',601,(142,119,119),(231,224,211),8,.04)
    yy=np.linspace(-1,1,H,dtype=np.float32)[:,None]
    polar=np.clip((np.abs(yy)-.48)/.32,0,1)[...,None]
    base=np.asarray(Image.open(OUT/'triton_albedo.jpg'),np.float32)
    pink=np.array((224,172,174),np.float32)
    base=base*(1-polar*.72)+pink[None,None,:]*(polar*.72)
    rng=np.random.default_rng(602)
    im=Image.fromarray(np.clip(base,0,255).astype(np.uint8)); d=ImageDraw.Draw(im,'RGBA')
    for i in range(42):
        x=int(rng.integers(0,W)); y=int(rng.integers(H//2,H-15))
        d.line([(x,y),(x+int(rng.integers(20,110)),y-int(rng.integers(2,12)))],fill=(91,77,82,80),width=int(rng.integers(1,4)))
    im.save(OUT/'triton_albedo.jpg',quality=92)


def pluto():
    n=palette_noise('pluto',701,(91,76,65),(207,190,162),9,.03)
    yy,xx=np.mgrid[0:H,0:W].astype(np.float32)
    # Tombaugh Regio: stylized bright heart centered near the leading hemisphere.
    cx,cy=W*.53,H*.47
    x=(xx-cx)/W*2.0
    y=(yy-cy)/H*2.0
    # implicit two lobes + lower taper, softened
    left=((x+.10)**2/.105**2+(y+.06)**2/.20**2)<1
    right=((x-.10)**2/.115**2+(y+.08)**2/.22**2)<1
    lower=(np.abs(x)<(.18*(1-np.clip((y+.05)/.48,0,1))+.015)) & (y>-.02) & (y<.43)
    heart=(left|right|lower)
    heartf=Image.fromarray((heart*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))
    a=np.asarray(heartf,np.float32)/255.0
    a=a[...,None]
    base=np.asarray(Image.open(OUT/'pluto_albedo.jpg'),np.float32)
    ice=np.array((239,232,213),np.float32)
    base=base*(1-a*.92)+ice[None,None,:]*(a*.92)
    save_rgb('pluto',base)


def titania_oberon():
    palette_noise('titania',801,(104,108,112),(202,205,201),8,.03)
    palette_noise('oberon',901,(67,65,64),(143,137,128),10,.03)
    for name,seed,count in [('titania',802,80),('oberon',902,145)]:
        rng=np.random.default_rng(seed)
        im=Image.open(OUT/f'{name}_albedo.jpg').convert('RGB'); d=ImageDraw.Draw(im,'RGBA')
        for i in range(count):
            x=int(rng.integers(0,W)); y=int(rng.integers(20,H-20)); r=int(rng.integers(2,13))
            d.ellipse((x-r,y-r,x+r,y+r),outline=(220,220,210,38),width=1)
        if name=='titania':
            for i in range(12):
                x=int(rng.integers(0,W)); y=int(rng.integers(60,H-60))
                d.line([(x,y),(x+160,y+35)],fill=(72,77,82,70),width=3)
        im.save(OUT/f'{name}_albedo.jpg',quality=91)


def phobos_deimos():
    for name,seed,dark,light in [('phobos',1001,(54,50,46),(126,116,103)),('deimos',1101,(67,62,55),(143,132,116))]:
        palette_noise(name,seed,dark,light,12,.0)
        rng=np.random.default_rng(seed+1)
        im=Image.open(OUT/f'{name}_albedo.jpg').convert('RGB'); d=ImageDraw.Draw(im,'RGBA')
        for i in range(100 if name=='phobos' else 55):
            x=int(rng.integers(0,W)); y=int(rng.integers(20,H-20)); r=int(rng.integers(2,18))
            d.ellipse((x-r,y-r*.8,x+r,y+r*.8),outline=(190,177,155,38),width=1)
        im.save(OUT/f'{name}_albedo.jpg',quality=91)


def detail_normals():
    # Tileable 512^2 procedural height-derived normal maps for close-up detail.
    for name,seed,scale in [('rock_detail',1201,2.8),('ice_detail',1202,1.1)]:
        rng=np.random.default_rng(seed)
        w=h=512
        n=field(w,h,rng,12,5)
        if name=='ice_detail':
            yy,xx=np.mgrid[0:h,0:w]
            n=n*.65 + (np.sin((xx*.055+yy*.018)+n*8)*.5+.5)*.35
        dx=(np.roll(n,-1,axis=1)-np.roll(n,1,axis=1))*scale
        dy=(np.roll(n,-1,axis=0)-np.roll(n,1,axis=0))*scale
        nz=np.ones_like(n)
        inv=1/np.sqrt(dx*dx+dy*dy+1)
        nx=-dx*inv; ny=-dy*inv; zz=nz*inv
        rgb=np.stack([nx*.5+.5,ny*.5+.5,zz*.5+.5],axis=-1)
        Image.fromarray((np.clip(rgb,0,1)*255).astype(np.uint8),'RGB').save(OUT/f'{name}_normal.png')


if __name__=='__main__':
    io(); europa(); ganymede(); callisto(); titan(); triton(); pluto(); titania_oberon(); phobos_deimos(); detail_normals()
    print('Generated artistic body maps and detail normals in', OUT)
