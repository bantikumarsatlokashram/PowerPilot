from PIL import Image,ImageDraw
s=1024
im=Image.new("RGBA",(s,s))
d=ImageDraw.Draw(im)
for y in range(s):
    t=y/s
    d.line((0,y,s,y),fill=(int(85+34*t),int(146-79*t),247))
mask=Image.new("L",(s,s));ImageDraw.Draw(mask).rounded_rectangle((0,0,s-1,s-1),248,255)
im.putalpha(mask)
d.arc((191,192,833,834),-60,240,fill="white",width=90)
import math
for a in (-60,240):
    x=512+276*math.cos(math.radians(a));y=513+276*math.sin(math.radians(a))
    d.ellipse((x-45,y-45,x+45,y+45),"white")
d.rounded_rectangle((464,144,560,550),48,fill="white")
im.save("Pilot.ico",sizes=[(x,x) for x in (16,24,32,48,64,128,256)])
im.resize((256,256),Image.Resampling.LANCZOS).save("Pilot.png")
