"""Single-page visual handoff: one locked reference and two matched game plates."""
import json
from PIL import Image, ImageDraw
from plate import font,text,BG,WHITE,BODY,TEAL,LABEL,image
from survey import BASE, OUT, png
from bench import sha

def run():
    key='24_secondhand_ghost/Bow.jpg';locked=BASE/'Art/Locked';art=locked/key
    assert sha(art.read_bytes())==json.loads((locked/'approved.json').read_bytes())['24']['files'][key]
    board=Image.new('RGB',(1640,1172),BG);d=ImageDraw.Draw(board)
    d.text((26,14),'Secondhand Ghost     /     The Mourner',font=font(39),fill=WHITE)
    d.text((28,74),'A forked jaw and chased cheek leaves follow the original cutwater. The violet eyes, horns, spar and centre tooth are untouched.',font=text(23),fill=BODY)
    x0=28
    for j,(s,color) in enumerate([('APPROVED    /    GHOST-v3',LABEL),('FLIGHT    /    04.4',BODY),('FLIGHT    /    PROPOSED',TEAL)]):
        x=x0+j*533;d.rectangle((x,128,x+517,130),fill=color);d.text((x,140),s,fill=color,font=font(19))
        im=Image.open(art).crop((783,770,1301,1390)) if j==0 else image(OUT/('before' if j==1 else 'after'),'face').crop((541,166,1059,786))
        board.paste(im,(x,176))
    d.text((28,815),'HELM ORBIT     /     ORIGINAL',font=font(19),fill=BODY);d.text((829,815),'HELM ORBIT     /     PROPOSED',font=font(19),fill=TEAL)
    for j,k in enumerate(('before','after')):board.paste(image(OUT/k,'helm').crop((407,556,1191,839)),(x0+j*801,852))
    d.text((29,1140),'Reference and renderer crops at native scale. Matched 1600 x 900 High · close inspection above, actual orbit below · no relighting or paint-over.',font=text(17),fill=BODY)
    png(OUT/'00-Review.png',board)
if __name__=='__main__':run()
