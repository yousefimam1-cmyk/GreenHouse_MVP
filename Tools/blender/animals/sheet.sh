#!/bin/bash
# sheet.sh out.jpg cols a.png b.png ... : contact sheet for reviewing
python3 - "$@" <<'P'
import sys
from PIL import Image
o,c=sys.argv[1],int(sys.argv[2]); I=[Image.open(f).convert('RGB') for f in sys.argv[3:]]; w=max(i.width for i in I); h=max(i.height for i in I); r=(len(I)+c-1)//c
S=Image.new('RGB',(w*c,h*r),(200,200,200)); [S.paste(i,((k%c)*w,(k//c)*h)) for k,i in enumerate(I)]; S.thumbnail((1700,1700)); S.save(o,quality=88)
P
