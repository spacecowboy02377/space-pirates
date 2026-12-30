"""Opt-in trial. Only check.py's private compilation directory receives these edits."""

# Keep Tag self-contained: Parallax also compiles the entire method in isolation.
TAG = '''            // Match the occupied event rail, radar, seven tabs and transient guide.
            int lines=0;var state=f.Session.State;var hand=f.Session.Self;
            for(int i=state.events.Count-1;i>=0&&lines<4;i--){
                var e=state.events[i];
                if((e.ship==hand.ship||e.ship==hand.aboard)&&state.frame-e.frame<=200)lines++;
            }
            float guide=(string.IsNullOrEmpty(u.warning)?74:120)+(string.IsNullOrEmpty(u.advice)?0:41)+39;
            void Clear(ref float x,ref float y,float half,float above,float below){
                x=Clamp(x,half+4,w-half-4);y=Clamp(y,above+4,h-202-below);
                if(y-above<229)x=Max(x,336+half);
                if(lines>0&&y+below>236&&y-above<243+29*lines)x=Max(x,329+half);
                if(y+below>h-408)x=Max(x,216+half);
                if(y+below>h-292)x=Min(x,w-164-half);
                if(x+half>w-327)y=Max(y,171+above);
                if(Abs(x-w*.5f)<292+half)y=Max(y,guide+above);
                if(!string.IsNullOrEmpty(u.activity)&&Abs(x-w*.5f)<166+half)y=Min(y,h-246-below);
            }
            bool trim=f.Trim!=Vector2.zero||u.room==(int)Room.Gun||u.room==(int)Room.Lookout;
            float unit=trim?.11f*h/Tan(f.Lens.fieldOfView*Deg2Rad*.5f):0;
            float rawX=sx+f.Trim.x*unit,rawY=sy-f.Trim.y*unit,tx=rawX,ty=rawY;
            if(trim)Clear(ref tx,ref ty,8,8,8);
            Clear(ref sx,ref sy,51,43,20);
            bool flip=trim&&Abs(tx-sx)<61&&ty>sy-53&&ty<sy-11;
            if(flip)Clear(ref sx,ref sy,51,20,45);
            float rangeY=flip?sy+23:sy-43;
'''

TRIM = '''            if(trim){
                // A constrained cue is an amber corner, never a false precision cross.
                bool clipped=tx!=rawX||ty!=rawY;var tint=clipped?gold:aqua;
                Box(tx-7,ty-1+(clipped?(rawY<ty?-6:6):0),15,2,tint);
                Box(tx-1+(clipped?(rawX<tx?-6:6):0),ty-7,2,15,tint);'''

MARKER = '''            // Leave the dot at its projected location; move only the nameplate.
            var u=f.Info;float top=(string.IsNullOrEmpty(u.warning)?74:120)+(string.IsNullOrEmpty(u.advice)?0:41)+(f.Toast==""?0:35);
            float floor=Abs(x-w*.5f)<292+width*.5f?top+4:0;
            if(x+width*.5f>w-327)floor=Max(floor,171);
            if(x-width*.5f<336)floor=Max(floor,229);
            float labelY=y-26<floor?Max(floor,y+5):y-26;
            Box(x-width*.5f,labelY,width,21,ink);
            Text(label,x-width*.5f,labelY,width,21,13,tint,2,TextAnchor.MiddleCenter);
            Box(x-2,y-2,4,4,tint);if(selected)Box(x-width*.5f,labelY+21,width,2,tint);'''


def replace(src, before, after):
    if src.count(before) != 1:
        raise RuntimeError('Trial site changed; run the current-source audit without --compare. Site: ' + before[:65])
    return src.replace(before, after)


def candidate(name, src):
    if name == 'CanvasHud.cs':
        start = '            Text("◇",sx-20,sy-20,40,40,34,accent,0,TextAnchor.MiddleCenter);Box(sx-51,sy-43,102,22,shade);Text(u.distance.ToString("0")+" m",sx-51,sy-43,102,22,14,accent,2,TextAnchor.MiddleCenter);'
        src = replace(src, start, TAG + start.replace('sy-43','rangeY'))
        return replace(src, '''            if(f.Trim!=Vector2.zero||u.room==(int)Room.Gun||u.room==(int)Room.Lookout){
                float unit=.11f*h/Tan(f.Lens.fieldOfView*Deg2Rad*.5f);float x=sx+f.Trim.x*unit,y=sy-f.Trim.y*unit;
                Box(x-7,y-1,15,2,aqua);Box(x-1,y-7,2,15,aqua);''', TRIM)
    return replace(src, '''            Box(x-width*.5f,y-26,width,21,ink);
            Text(label,x-width*.5f,y-26,width,21,13,tint,2,TextAnchor.MiddleCenter);
            Box(x-2,y-2,4,4,tint);if(selected)Box(x-width*.5f,y-5,width,2,tint);''', MARKER)
