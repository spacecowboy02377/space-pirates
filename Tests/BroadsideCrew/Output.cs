using Solar;

static partial class Crew {
    record Opening(int design, int crew, string assignment, int guns, int screens, int portLoss,
                   int starboardLoss, int dealt, int taken, int shotsStopped, int resolvedByTick);

    static Opening Engage(int design, int crew, bool split, bool guard) {
        var m = new Battle(design, crew, crossfire:true);
        int guns = Math.Min(split ? 8 : 4, crew - (guard ? 2 : 1));
        var shooters = m.Team.Skip(1).Take(guns).ToArray();
        for (int i = 0; i < guns; i++) shooters[i].Station(Room.Gun, split ? i : 2*i+1);
        if (guard) m.Team.Last().Station(Room.Lookout, 0);
        m.Tick(3);
        Need(World.Helm(m.Team.First().Hand, m.Home) && m.Team.All(p => !p.Hand.bot), "uncrewed helm");
        var shots = shooters.Select(p => p.Shoot(m.Beam(p.Hand.slot), 0)).ToArray();
        foreach (var enemy in m.Raiders) enemy.Shoot(m.Home, 2);
        if (guard) m.Team.Last().Screen();
        Need(m.W.shots.Count == guns + 8 && shots.Select(b => b.gunner).Distinct().Count() == guns,
             "incorrect crossfire or gunner count");
        int elapsed = 0;
        while (m.W.shots.Count > 0 && elapsed < 18) { m.Tick(1); ++elapsed; }
        Need(m.W.shots.Count == 0, "unresolved opening");
        if (elapsed%3 != 0) m.Tick(3-elapsed%3);
        m.CompareHull();
        int port = (int)(100-m.West.hull), starboard = (int)(100-m.East.hull), taken = (int)(100-m.Home.hull);
        int blocked = m.Receipts.Count(e => e.kind == "flare" && e.ship != m.Home.id);
        Need(shots.All(b => b.damage == 24) && port == 24*shots.Count(b => b.target == m.West.id)
             && starboard == 24*shots.Count(b => b.target == m.East.id),
             $"{design}/{crew} cannon damage: {port}+{starboard}, split={split}, screen={guard}");
        Need(taken == (guard ? 0 : 72) && blocked == (guard ? 8 : 0) && m.Home.ammo == 70-guns,
             $"{design}/{crew} incoming: {taken} lost; {blocked} blocked; {m.Home.ammo} left");
        return new Opening(design, crew, (split ? "both" : "starboard") + (guard ? "+L" : ""),
                           guns, 6-m.Home.flares, port, starboard, port+starboard, taken, blocked, elapsed);
    }

    static List<Opening> Openings() {
        var rows = new List<Opening>();
        foreach (int design in Designs) {
            foreach (bool split in new[] {false, true}) {
                foreach (bool guard in new[] {false, true}) {
                    var series = Sizes.Select(n => Engage(design, n, split, guard)).ToList();
                    Need(series[0].dealt < series[1].dealt && series[1].dealt < series[2].dealt
                         && (split ? series[2].dealt < series[3].dealt : series[2].dealt == series[3].dealt),
                         "unexpected scaling or one-beam saturation");
                    rows.AddRange(series);
                }
            }
        }
        return rows;
    }
}
