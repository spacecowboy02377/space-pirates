"""Build and apply one reviewable patch, only against private copies of the two original entry points."""
import difflib, json, hashlib, subprocess, shutil
from managed import here,base,out
js='Playtest/src/'
cs='Unity/Assets/Scripts/Client/'
files={js+'stage.js':[("import {Manometer} from './manometer.js';", "\nimport {Nameboard} from './nameboard.js';"),
                      ('this.manometer=new Manometer(this.cabin);', '\n  this.nameboard=new Nameboard(this.cabin,this.yard);'),
                      ('this.manometer?.draw(s,h);', '\n  this.nameboard?.draw(w,s,h);')],
       cs+'OrbitalStage.cs':[('readonly Manometer manometer;', '\n        readonly Nameboard nameboard;'),
                            ('manometer=new Manometer(kit,cabin);lanterns=new CabinLighting(kit,cabin);', '\n            nameboard=new Nameboard(kit,cabin);'),
                            ('lanterns.Draw(ui.lamps??CabinLamp.Bank(w,s));', '\n                nameboard.Draw(w,s,self);')]}

def main():
    stage=out/'Applied';stage.mkdir(exist_ok=True);changes={};diff=[]
    for path,sites in files.items():
        p=stage/path;p.parent.mkdir(parents=True,exist_ok=True)
        initial=(base/path).read_text('utf8');p.write_text(initial,'utf8',newline='\n');result=initial
        for old,add in sites:
            assert result.count(old)==1,old
            result=result.replace(old,old+add)
        changes[path]=initial,result
    for path in (js+'nameboard.js',cs+'Nameboard.cs'):
        source=here/path
        if not source.exists():continue
        (stage/path).unlink(missing_ok=True)
        changes[path]='',source.read_text('utf8')
    for path,(old,new) in changes.items():
        diff.append(f'diff --git a/{path} b/{path}\n')
        if not old:diff.append('new file mode 100644\n')
        diff.extend(difflib.unified_diff(old.splitlines(True),new.splitlines(True),'a/'+path if old else '/dev/null','b/'+path,n=2))
    patch=out/'Nameboard.patch';patch.write_text(''.join(diff),'utf8',newline='\n')
    for args in [['--check'],[]]:subprocess.run(['git','apply','--no-index',*args,patch],cwd=stage,check=True)
    for path,(_,new) in changes.items():assert (stage/path).read_text('utf8')==new,path
    print('Private apply passed:',patch.stat().st_size,hashlib.sha256(patch.read_bytes()).hexdigest(),list(changes))
if __name__=='__main__':main()
