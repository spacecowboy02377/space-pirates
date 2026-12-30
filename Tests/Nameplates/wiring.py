"""Trial substitutions on snapshot strings only. No writes to Session, Client or Flight."""
JS="""// Same public signed Hand.id and cell budget as Solar.Callsigns.Pirate.
export function callsign(p,cells=16){
 const tag=p.id<0?'B'+(-p.id):'P'+p.id,name=p.name||'';
 let room=cells-tag.length-1,n=0;
 for(const c of name){
  const size=c.charCodeAt(0)>127||'DHMNQWmw'.includes(c)?2:1;
  if(room<size+(n+1<name.length?1:0))break;
  room-=size;n++;
 }
 return n?tag+' '+name.slice(0,n).trimEnd()+(n<name.length?'…':''):tag;
}
"""
EDITS={
    'Instruments.cs': [
        ('label=S.name,','label=Callsigns.Vessel(S),'),
        ('target=t?.name??','target=Callsigns.Vessel(t)??'),
    ],
    'Telemetry.cs': [('r.duel=foe.name+', 'r.duel=Callsigns.Pirate(foe,16)+')],
    'Panels.cs': [
        ('"Sail to "+r.target','"Sail to "+(Callsigns.Vessel(t,13)??r.target)'),
        ('a.name+" #"+a.id,','Callsigns.Vessel(a),'),
        ('occupant?.name??"Free"','Callsigns.Pirate(occupant,13)??"Free"'),
        ('"Board "+r.target','"Board "+Callsigns.Vessel(t,13)'),
        ('"Promote "+W.Player(pick)?.name','"Promote "+Callsigns.Pirate(W.Player(pick),11)'),
        ('"Flag: "+x.name','"Flag: "+Callsigns.Vessel(x,13)'),
        ('"Order ")+x.name,recall?"To flagship":r.target','"Order ")+Callsigns.Vessel(x,13),recall?"To flagship":Callsigns.Vessel(t,13)??r.target'),
        ('"Release helm","Stay allied"','"Release helm "+Callsigns.Vessel(x,0),"Stay allied"'),
        ('p.name+(where.Length==0?', 'Callsigns.Pirate(p,where.Length==0?18:where.Length<=6?12:9)+(where.Length==0?'),
    ],
    'TacticalDisplay.cs': [
        ('Clamp(label.Length*7.8f','Clamp(Callsigns.Cells(label)*7.8f'),
        ('Marker(pos,hand.name+','Marker(pos,Callsigns.Pirate(hand,16)+'),
    ],
    'CanvasHud.cs': [('Text(p.name+"   /   "','Text(Callsigns.Pirate(p,11)+"   /   "')],
    'stage.js': [("import * as T from 'three';", "import * as T from 'three';\nimport {callsign} from './hud.js';"),
                 ("(chosen?'› ':'')+p.name+", "(chosen?'› ':'')+callsign(p)+")],
    'hud.js': [('export class Readout {',JS+'export class Readout {'),
               ('bar(hand.name,hand.hp', 'bar(callsign(hand,13),hand.hp')],
}

def wire(name,text):
    for old,new in EDITS.get(name,[]):
        if text.count(new)==1:
            continue
        if text.count(old)!=1:
            raise ValueError(f'{name}: trial site changed: {old!r}. Run actual without --trial.')
        text=text.replace(old,new)
    return text
