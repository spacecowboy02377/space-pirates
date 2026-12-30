// Compile the real guest Info getter, F dispatcher and paint predicate without a Unity runtime.
// Only the event type, trim, sound and save collaborators are stand-ins.
import {readFileSync, writeFileSync} from 'node:fs';
import {join} from 'node:path';
const [client,out]=process.argv.slice(2);
function fragment(file,start,end){
 const src=readFileSync(join(client,file),'utf8'),a=src.indexOf(start),b=src.indexOf(end,a);
 if(a<0||b<0)throw Error(`Cannot isolate ${file} ${start}`);
 return src.slice(a,b);
}
writeFileSync(out,`using System;
using Solar;
sealed class FlightDispatch {
    readonly GameSession Session;
    readonly Instruments Panel;
    public FlightDispatch(GameSession g,Instruments panel){Session=g;Panel=panel;Info=Panel.View();}
    bool AtControls=>Info!=null;
    public bool Hidden {get;set;}
    bool Playing=>Session.Vessel!=null;
    (float x,float y) Trim;
    bool saveFailed=false;
    void Save(bool final=false){}
    readonly Sound audioBus=new Sound();
    class Sound {public void Click(){}}
    enum EventType {Repaint}
    static class Event {public static readonly PaintEvent current=new PaintEvent();}
    class PaintEvent {public EventType type=>EventType.Repaint;}
    ${fragment('Flight.cs','Readout info;World shown;','public bool Playing=>')}
    ${fragment('Flight.cs','public void Press(string key){','void AdvanceClock(){')}
    public bool Paint(){
        var f=this;var u=Info;var s=Session.Vessel;
        ${fragment('CanvasHud.cs','bool engaged=s.focus','if(Button("F    "+u.secondary')}
        return engaged;
    }
}
`);
