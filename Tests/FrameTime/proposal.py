"""Construct an exact review diff, never patch the project tree. Refuse source drift."""
from difflib import unified_diff


def stage(root, scratch, output):
    result = {}
    diff = []

    def propose(relative, changes):
        path = root / relative
        original = text = path.read_text(encoding='utf-8')
        for before, after in changes:
            if text.count(before) != 1:
                raise SystemExit(f'{relative}: expected one copy of {before[:60]!r}; review source drift')
            text = text.replace(before, after)
        copy = scratch / path.name
        copy.write_text(text, encoding='utf-8')
        result[path] = copy
        diff.extend(unified_diff(original.splitlines(True), text.splitlines(True), 'a/'+relative, 'b/'+relative))

    move = """  const x=axis('KeyA','KeyD'),z=axis('KeyS','KeyW'),y=state.ui.room===1?axis('KeyQ','KeyE'):0,code=`${x}/${y}/${z}`;
  if(fixed!==code||now>=moveAt&&(x||y||z)){send({op:'move',x,y,z});moveAt=now+78;fixed=code;}"""
    propose('Playtest/src/flight.js', [
        (move, '  sendMovement(now);'),
        (' held.add(e.code);', ' held.add(e.code);if(axes.has(e.code))sendMovement(performance.now());'),
        ('held.delete(e.code);', 'if(held.delete(e.code)&&axes.has(e.code))sendMovement(performance.now());'),
        ("window.addEventListener('blur',resetInput);", """window.addEventListener('blur',resetInput);
document.addEventListener('visibilitychange',()=>{if(document.hidden)resetInput();});"""),
        ('function frame(now){', """const axes=new Set(['KeyA','KeyD','KeyS','KeyW','KeyQ','KeyE']);
function sendMovement(now){
  if(!inGame||pause||document.hidden||!state?.ui)return;
"""+move+"""
}
// Renew the 12-tick helm lease even when rendering is throttled. Never renew a hidden page.
setInterval(()=>{if(held.size)sendMovement(performance.now());},80);
function frame(now){"""),
    ])
    propose('Unity/Assets/Scripts/Simulation/Damage.cs', [
        ("""                    p.tank=Max(0,p.tank-Dt);
                    if(p.tank==0){""", """                    // Spend a whole tick of air before damaging the first uncovered tick.
                    if(p.tank>0)p.tank=Max(0,Round(p.tank*30)-1)/30f;
                    else{"""),
    ])
    propose('Playtest/Host/Bridge.cs', [
        ('    async Task Frame(CancellationToken ct){', '    Task Frame(CancellationToken ct){'),
        ('''        await ws.SendAsync(Encoding.UTF8.GetBytes(Codec.Print(data)),WebSocketMessageType.Text,true,ct);dirty=0;''',
         """        dirty=0;
        return ws.SendAsync(Encoding.UTF8.GetBytes(Codec.Print(data)),WebSocketMessageType.Text,true,ct);"""),
        ('        var receiving=Read(ct);','        Task pending=Task.CompletedTask;\n        var receiving=Read(ct);'),
        ('                for(int i=0;i<60&&input.Reader',"""                var previous=game;bool wasPaused=paused;
                for(int i=0;i<60&&input.Reader"""),
        ("""                var now=watch.Elapsed.TotalSeconds;owed+=Math.Min(.24,now-at);at=now;
                while(owed>=World.Dt){if(game!=null&&!paused)game.Tick();owed-=World.Dt;}""",
         """                var now=watch.Elapsed.TotalSeconds;
                if(game!=previous)owed=0;
                else if(game?.Hosting==true&&!wasPaused)owed+=now-at;
                at=now;
                // Limit CPU per pump, not elapsed time. Pause retains only active debt.
                for(int step=0;!paused&&step<8&&owed>=World.Dt;step++){game.Tick();owed-=World.Dt;}"""),
        ('                if((dirty==1||game?.State!=null',"""                // Only one send may be active; coalesce unsent views, never queue a world per tick.
                if(!pending.IsCompleted)continue;
                await pending;
                if((dirty==1||game?.State!=null"""),
        ('                    await Frame(ct);sent=', '                    pending=Frame(ct);sent='),
        ('                while(voice.TryDequeue(out var b))await ws.SendAsync(b,WebSocketMessageType.Binary,true,ct);',
         """                while(pending.IsCompleted&&voice.Count!=0){
                    await pending;pending=ws.SendAsync(voice.Dequeue(),WebSocketMessageType.Binary,true,ct);
                }"""),
        ('cancel.Cancel();Close();try{await receiving;}', 'cancel.Cancel();Close();try{await Task.WhenAll(receiving,pending);}'),
    ])
    (output/'proposed.diff').write_text(''.join(diff),encoding='utf-8',newline='\n')
    return result
