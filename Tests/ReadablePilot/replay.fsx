// Run in F# Interactive against an existing Flight assembly, not its entry point.
open System
open System.Globalization
open System.IO
open Solar

CultureInfo.CurrentCulture <- CultureInfo.InvariantCulture
let need condition message = if not condition then failwith message
let write file obj = File.AppendAllText(file,Codec.Print(obj) + "\n")
let tag id = "#" + string id
let player id = if id > 0 then "P" + string id else "B" + string (-int64 id)
let checkTag (s:string) (expected:string) =
    need (s.Split(' ') |> Array.contains expected) ("No complete " + expected + " in " + s)
let fresh design =
    let g = GameSession()
    g.Begin(Passage(design=design, crew=12, name="Éléonore de la Mer"))
    let w = g.State
    for id in 2..12 do
        need (w.Launch(id,"Pilot " + string id,design,3) <> null) "Launch failed"
    need (w.ships.Count = 12 && w.Launch(13,"Spare",design,3) = null) "Not at hull limit"
    g, Instruments(g)
let show (u:Instruments) tab =
    if (u.View()).tab <> tab then u.Press("tab:" + string tab)
    let view = u.View()
    need (view.tab = tab) ("Unexpected panel " + view.heading)
    view
let row (v:Readout) key = v.items |> Seq.filter (fun i -> i.key = key) |> Seq.exactlyOne
let action (v:Readout) key = v.items |> Seq.filter (fun i -> i.key = key || i.key.StartsWith(key+":")) |> Seq.exactlyOne
let select (u:Instruments) id =
    u.Press((row (show u 1) ("target:"+string id)).key)
    need (u.Target = id) "Wrong target"
let emit label (g:GameSession) (v:Readout) =
    need (g.State.ships.Count = 12) "Lost a vessel"
    write "frames.jsonl" {| name=label; world=g.State; ui=v; id=g.Id; signal=g.NoticeId; notice=g.Notice |}
let hit (w:World) (s:Ship) zone amount =
    need (w.Hit(s,zone,amount) <> null) ("Hit refused on " + tag s.id)
let capture (g:GameSession) (u:Instruments) (s:Ship) =
    let w = g.State
    hit w s Area.Drive 40.f
    select u s.id
    let board = action (show u 5) "board"
    checkTag board.text (tag s.id)
    u.Press(board.key)
    need (g.Self.aboard = s.id) "Wrong boarding destination"
    need (w.Act(w.Captain(s.id).id,Order(op="yield"))) "Surrender refused"
    u.Press((action (show u 5) "accept").key)
    need (s.mode = Mode.Prize && not s.rescueHull && s.grantor = g.Vessel.id) "No prize"
let appoint (g:GameSession) (u:Instruments) (s:Ship) =
    select u s.id
    let v = show u 5
    let promote = action v "appoint"
    checkTag promote.text (player v.pick)
    u.Press(promote.key)
    need (s.leader = g.Vessel.id && s.mode = Mode.Sailing && g.State.Captain(s.id).id = v.pick) "Wrong promotion"
    u.Press((action (show u 5) ("release:"+string s.id)).key)
    need (s.order = 0 && s.nav = 0) "Release failed"

// Do not assign IDs: raise the shared event counter, lose every hull and use real relaunches.
let replaceAll (g:GameSession) =
    let w = g.State
    let prior = w.ships |> Seq.map (fun s -> s.id) |> Seq.toArray
    for _ in 1..10000 do need (g.Input(Order(op="assist"))) "Watch switch failed"
    for s in w.ships do hit w s Area.Hull 120.f
    for _ in 1..155 do g.Tick()
    for captain in 1..12 do need (w.Act(captain,Order(op="relaunch"))) "Recommission failed"
    for _ in 1..365 do g.Tick()
    need (prior |> Array.forall (fun old -> isNull (w.Find(old)))) "Reused retired ID"
    need (w.ships |> Seq.forall (fun s -> s.id >= 10000 && s.protection = 0.f)) "Need large live IDs"
    // Controlled equal ranges: no distance or design cue can disambiguate the rows.
    for i in 1..11 do
        let a = 2.f * MathF.PI * float32 i / 11.f
        w.ships[i].p <- g.Vessel.At(50.f * cos a,0.f,50.f * sin a)
    prior
let names = [|"Frédérique La Pérouse"; "Χριστόφορος Ταξιδιώτης"; "Александр Александрович";
              "星海号航海士星空海盗船长远航大副星河航行"; "北極星の船長と永遠に続く航海の物語です";
              "바다를건너우주끝까지항해하는선장님만세"; "קפטן הספינה הוותיקה"; "قائد السفينة السريعة";
              "WmMWQMWmMWQMWmMWQMWmMWQM"; "Münchener-Langstrecke"; "Łukasz_Żeglarz_Zachodni" |]
let roster (g:GameSession) (u:Instruments) =
    let w = g.State
    names |> Array.iteri (fun i raw ->
        let safe = GameSession.Clean(raw)
        let h = w.Enlist(100001+i,safe,g.Vessel.id)
        need (h <> null && h.name = safe && safe.Length <= 18 && raw.Length > safe.Length) ("Name fixture " + raw))
    let v = show u 5
    let picks = v.items |> Seq.filter (fun item -> item.key.StartsWith("pick:")) |> Seq.toArray
    need (picks.Length = 12) "Not a full roster"
    for choice in picks do
        let id = int (choice.key.Split(':')[1])
        checkTag choice.text (player id)
        u.Press(choice.key)
        let marked = u.View()
        need (marked.pick = id && (row marked choice.key).tone = 1) "Wrong crew member selected"
    emit "crew-names" g (u.View())

let mutable locks, quotes, forecasts, orders = 0,0,0,0
let chart (g:GameSession) (u:Instruments) label =
    let w = g.State
    let initial = show u 1
    let contacts = w.ships |> Seq.filter (fun s -> s.id <> g.Vessel.id) |> Seq.toArray
    need (contacts.Length = 11) "Missing contacts"
    let targets = initial.items |> Seq.filter (fun i -> i.key.StartsWith("target:")) |> Seq.toArray
    need (targets.Length = 12 + w.nodes.Count && (targets |> Seq.distinctBy (fun i -> i.key) |> Seq.length) = targets.Length) "Duplicate target keys"
    for s in contacts do
        let key = "target:"+string s.id
        checkTag (row initial key).text (tag s.id)
        select u s.id
        let v = show u 1
        checkTag v.target (tag s.id)
        checkTag v.label (tag g.Vessel.id)
        let selected = v.items |> Seq.filter (fun i -> i.key.StartsWith("target:") && i.tone=1) |> Seq.exactlyOne
        need (selected.key = key && v.locked = s.id) "Highlight is not the lock"
        let course = action v "course"
        checkTag course.text (tag s.id)
        if s = contacts[contacts.Length-1] then emit label g v
        u.Press(course.key)
        need (g.Vessel.nav = s.id) "Fresh course misrouted"
        u.Press((action (u.View()) "course").key)
        need (g.Vessel.nav = 0) "Course did not cancel"
        locks <- locks + 1

let commerce (g:GameSession) (u:Instruments) =
    let w = g.State
    u.Press("dock")
    u.Press("market")
    need (g.Vessel.docked && g.Self.room=Room.Market) "Could not reach market"
    for booth in 0..2 do
        g.Self.x <- float32(booth-1)*7.f
        g.Self.z <- 4.f
        let v = show u 6
        emit ("trade-"+string booth) g v
        if booth < 2 then
            for i in (if booth=0 then [0..3] else [4..6]) do
                let item = row v ("buy:"+string i)
                need (item.text.StartsWith(World.Goods[i]+" ") && item.sub=string World.Prices[i]+" cr") "Wrong item quote"
        else
            for i in 1..3 do need ((row v ("quest:"+string i)).sub="+175 cr") "Wrong job quote"
            u.Press((row v "quest:1").key)
    u.Press("dock")
    need (not g.Vessel.docked && g.Self.contract=1) "No iron contract"
    for n in w.nodes do
        let material = if n.gold then "Gold" else "Iron"
        let key = "target:"+string n.id
        select u n.id
        let v = show u 1
        let title = material+" · "+string n.id
        let quote = string n.duration+" s · "+string n.worth+" cr"
        need (v.target = title && (row v key).text.StartsWith(title+" / ") && v.details = quote) "Deposit identity or price changed"
        quotes <- quotes + 1
        u.Press((action v "course").key)
        let plotted = u.View()
        let route = plotted.items[0]
        need (route.key="" && route.text.StartsWith(material+" "+tag n.id+" / ETA ~")) "Route not attached to plotted deposit"
        need (g.Vessel.nav=n.id) "Plotted wrong deposit"
        let ship = w.ships[1]
        select u ship.id
        let switched = u.View()
        checkTag switched.target (tag ship.id)
        need (switched.items[0].text.StartsWith(material+" "+tag n.id+" / ETA ~") && g.Vessel.nav=n.id) "Hull lock rewrote the flight forecast"
        checkTag (action switched "course").text (tag ship.id)
        let name = material + "-" + string n.id
        emit ("price-"+name) g plotted
        emit ("split-"+name) g switched
        u.Press((action switched "course").key)
        need (g.Vessel.nav=ship.id && (u.View()).items[0].key<>"") "Intercept retained a deposit forecast"
        u.Press((action (u.View()) "course").key)
        forecasts <- forecasts+1

let fleet (g:GameSession) (u:Instruments) =
    let w = g.State
    let escorts = [w.ships[1];w.ships[2];w.ships[3]]
    for s in escorts do
        capture g u s
        appoint g u s
    for i in [4;5] do capture g u w.ships[i]
    let nominee = w.Enlist(100020, GameSession.Clean(names[3]),g.Vessel.id)
    need (nominee <> null) "No open berth for prize nominee"
    let prizes = [w.ships[4];w.ships[5]]
    for s in prizes do
        select u s.id
        u.Press((row (show u 5) ("pick:" + string nominee.id)).key)
        let v = show u 5
        let p = action v "appoint"
        checkTag p.text (player v.pick)
        checkTag v.target (tag s.id)
        need (p.key = sprintf "appoint:%i:%i" v.pick s.id) "Unbound promotion"
        emit ("prize-"+string s.id) g v
    let targets = [for i in [1;2;3;6;7;8;9;10;11] -> w.ships[i].id] @ [-1;w.nodes[0].id;w.nodes[1].id]
    for id in targets do
        select u id
        let v = show u 5
        for s in escorts @ prizes do checkTag (row v ("target:"+string s.id)).text (tag s.id)
        for s in escorts do
            let cmd = action v ("command:"+string s.id)
            checkTag cmd.text (tag s.id)
            let recall = s.id = id
            let aim = if recall then g.Vessel.id else id
            if recall then need (cmd.text.StartsWith("Recall ") && cmd.sub="To flagship") "Wrong recall"
            elif not (isNull (w.Find(id))) then checkTag cmd.sub (tag id)
            else need (cmd.sub=v.target) "Order to wrong non-ship"
            let others = escorts |> List.filter ((<>) s) |> List.map (fun other -> other,other.order)
            u.Press(cmd.key)
            need (s.nav = aim && s.order = aim && List.forall (fun (t:Ship,n) -> t.order=n) others) "A different escort moved"
            orders <- orders+1
        if id = escorts.Head.id || id=w.ships[11].id || id=w.nodes[0].id then emit ("orders-"+string id) g (show u 5)
        for s in escorts do
            let release = action (show u 5) ("release:"+string s.id)
            checkTag release.text (tag s.id)
            u.Press(release.key)
            need (s.order=0 && s.nav=0 && s.leader=g.Vessel.id) "Incorrect release"

// Temporary diagnostic pressure only: real hull names are fixed by design, not named by players.
let stress (g:GameSession) (u:Instruments) =
    for i in 1..11 do
        g.State.ships[i].name <- String.replicate 4 names[i-1]
    select u g.State.ships[8].id
    emit "long-chart" g (show u 1)
    let long = show u 5
    for i in 1..3 do
        let cmd = action long ("command:"+string g.State.ships[i].id)
        checkTag cmd.text (tag g.State.ships[i].id)
        checkTag cmd.sub (tag g.State.ships[8].id)
    emit "long-crew" g long
    for i in 1..11 do
        let s = g.State.ships[i]
        let old = s.id
        s.id <- Int32.MaxValue-11+i
        for h in g.State.people do if h.ship=old then h.ship <- s.id
    chart g u "synthetic-chart"
    select u Int32.MaxValue
    let v = show u 5
    for i in 1..3 do
        let s = g.State.ships[i]
        let cmd = action v ("command:"+string s.id)
        checkTag cmd.text (tag s.id)
        checkTag cmd.sub (tag Int32.MaxValue)
        u.Press(cmd.key)
        need (s.order=Int32.MaxValue) "Boundary command changed ID"
    emit "synthetic-crew" g (u.View())

// Trial only: a named row is an intent, not the unconstrained Enter / B shortcut.
// Never parse captions. Keep the same key for the same action on the same ship and lock.
let token (g:GameSession) (v:Readout) (a:Choice) =
    v.ship, v.tab, v.locked, a.key, (g.Vessel.nav = v.locked && a.key.StartsWith("course")), g.Self.aboard
let dispatch trial (g:GameSession) (u:Instruments) intent (button:Choice) =
    let valid () =
        let live = u.View()
        live.items |> Seq.exists (fun a -> a.key=button.key && token g live a = intent)
    if not trial || valid() then u.Press(button.key)

// Draw first, allow a normal change in eligibility, then press the unchanged button key.
let race kind trial redraw =
    let g,u = fresh 24
    let w = g.State
    let replacement = kind="replacement"
    if replacement then replaceAll g |> ignore
    let dest,other = w.ships[1],w.ships[2]
    let boarding = kind="board"
    let ordering = kind="command" || replacement
    if boarding then
        for s in [dest;other] do hit w s Area.Drive 40.f
    elif not replacement then
        need (w.Act(2,Order(op="course", n = -1))) "No harbour course"
        for _ in 1..900 do if V.Distance(dest.p,Orbit.Port()) > 99.f then g.Tick()
    if ordering then
        capture g u other
        appoint g u other
    select u dest.id
    let tab = if kind="course" then 1 else 5
    let drawn = show u tab
    let prefix = if ordering then "command:"+string other.id else kind
    let button = action drawn prefix
    let intent = token g drawn button
    checkTag (if ordering then button.sub else button.text) (tag dest.id)
    let record = not trial && redraw
    if record then emit ("before-"+kind) g drawn
    if boarding then hit w dest Area.Hull 120.f
    elif replacement then
        // World.Leave without a reservation models an expired, idle caretaker at capacity.
        w.Leave(w.Captain(dest.id).id)
        let launched = w.Launch(13,"Replacement",24,3)
        need (launched<>null && w.ships.Count=12 && w.Find(dest.id)=null && launched.id<>dest.id) "Idle vessel not replaced"
    else need (w.Act(2,Order(op="dock"))) "Dock refused"
    let applied () = if boarding then g.Self.aboard elif ordering then other.order else g.Vessel.nav
    need (applied() = 0) "Action already active"
    if redraw then
        let refreshed = u.View()
        if record then emit ("swap-"+kind) g refreshed
    dispatch trial g u intent button
    let after = u.View()
    let received = applied()
    if record then emit ("after-"+kind) g after
    need (after.locked<>dest.id && w.Find(after.locked)<>null) "No real, different replacement lock"
    if trial then
        need (received=0) "Trial switched ships"
        let fresh = action after prefix
        dispatch true g u (token g after fresh) fresh
        need (applied()=after.locked) "Trial blocked a deliberate new action"
    write "races.jsonl" {| kind=kind; trial=trial; redraw=redraw; drawn=button; requested=dest.id; lockAfter=after.locked; applied=received; fresh=applied() |}
    if record then printfn "%s: %s / %s [%s] requested %i, applied %i" kind button.text button.sub button.key dest.id received

for design in [2;5;10;24] do
    let g,u = fresh design
    chart g u ("design-"+string design)
    if design=24 then commerce g u
let full,crewUI = fresh 24
roster full crewUI
let big,ui = fresh 24
let retired = replaceAll big
chart big ui "replacements"
select ui big.State.ships[6].id
fleet big ui
stress big ui
write "checks.json" {| locks=locks; quotes=quotes; forecasts=forecasts; orders=orders; retired=retired |}
printfn "Fresh locks %i, prices %i, forecasts %i, orders %i" locks quotes forecasts orders
for op in ["course";"command";"board";"replacement"] do
    for trial in [false;true] do
        for redraw in [false;true] do race op trial redraw
