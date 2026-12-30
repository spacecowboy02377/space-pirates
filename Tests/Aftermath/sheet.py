"""Compare saved 960x540 primary WebGL frames. No retiming or drawn alterations."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

EVIDENCE=Path(__file__).resolve().parents[2]/'Evidence'
OUT=EVIDENCE/'Aftermath'
old,new=EVIDENCE/'Breakup/frames',OUT/'WebGL/frames'
sheet=Image.new('RGB',(1312,964),'#0B1523')
ink=ImageDraw.Draw(sheet)


def label(x,y,text,size=17,colour='#DEE9F1',bold=False):
    font=ImageFont.truetype('C:/Windows/Fonts/'+('segoeuib' if bold else 'segoeui')+'.ttf',size)
    ink.text((x,y),text,font=font,fill=colour)


def picture(x,y,folder,file,cut=False):
    with Image.open(folder/(file+'.png')) as source:
        image=source.convert('RGB')
        if cut:
            image=image.crop((260,164,516,308))
        sheet.paste(image.resize((416,234),Image.Resampling.LANCZOS),(x,y))


label(20,9,'AFTERMATH   /   106',19,'#73E3D4',True)
label(238,7,'Secondhand Ghost   •   Moving wreckage and surviving sail cuts',23,bold=True)
label(20,47,'Same managed packets and ship assets. Top row: full viewport. Lower rows: matching fore-curtain crops at the loss tick.',17,'#ADC2D6')
rows=[
 [('Split at 35.844 m/s',new,'coast-home-lost'),('Stage-P    +1 s   /   hull lagged behind',old,'coast-home-age30'),('Current    +1 s   /   hull travels with plates',new,'coast-home-age30')],
 [('Split    /    disabled, before loss',new,'hit-home-disabled'),('Stage-P    /    cleared on impact',old,'hit-home-lost'),('Current    /    cut intact on impact',new,'hit-home-lost')],
 [('Air loss    /    before loss',new,'air-home-drain'),('Stage-P    /    cleared with last reserve',old,'air-home-lost'),('Current    /    cut intact, no blast',new,'air-home-lost')]]
for j,row in enumerate(rows):
    for i,(caption,folder,frame) in enumerate(row):
        x,y=20+i*428,86+j*280
        label(x,y,caption,17,('#DCE8EF','#FBC883','#73E3D4')[i],True)
        picture(x,y+30,folder,frame,j>0)
label(20,926,'Flight WebGL   /   SwiftShader     •     Removing the retained cut changed 1,143 pixels on impact and 1,141 on air loss. Restoring it left zero residual.',16,'#ADC2D6')
sheet.save(OUT/'comparison.png')
