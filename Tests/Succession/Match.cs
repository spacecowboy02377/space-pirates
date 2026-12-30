using System;
using System.Collections.Generic;
using System.Linq;
using Solar;

static partial class Succession {
    // Only the transport is local. Orders go to GameSession.Receive; each peer owns its decoded world.
    sealed class Match {
        public readonly GameSession Host = new GameSession();
        public readonly Ship Home;
        public World W => Host.State;
        readonly Dictionary<int, GameSession> peers = new Dictionary<int, GameSession>();
        int nextPeer, denials;

        public Match(int crew, int design = 2) {
            Host.Send = (to, packet) => {
                if (packet[0] == Codec.Denied) denials++;
                peers[to].Receive(0, packet);
            };
            Host.Begin(new Passage { name = "Skipper", design = design, crew = crew, raid = false });
            Home = Host.Vessel;
        }
        public GameSession Join(int ship, int crew = 3, int design = 10, string resume = null) {
            int peer = ++nextPeer;
            var client = new GameSession();
            peers.Add(peer, client);
            client.Send = (_, packet) => Host.Receive(peer, packet);
            client.Request(new Passage { name = "Hand" + peer, design = design, crew = crew, join = ship, resume = resume });
            if (client.Self == null || client.Self.bot || ship != 0 && client.Self.ship != ship)
                throw new InvalidOperationException($"peer {peer} join ship {ship}: {client.Notice}");
            return client;
        }
        public void Drop(GameSession client) {
            int key = peers.Single(entry => entry.Value == client).Key;
            Host.Disconnect(key);
            peers.Remove(key);
        }
        public GameSession Resume(GameSession client) {
            int id = client.Id, ship = client.Self.ship;
            Drop(client);
            var back = Join(ship, resume: client.Resume);
            Check(back.Id == id, "fresh berth instead of resuming original hand");
            return back;
        }
        public Hand H(GameSession player) => W.Player(player.Id);
        public void Tick(int frames) {
            for (int i = 0; i < frames; i++) Host.Tick();
        }
        public void Sync() {
            Tick(3 - W.frame % 3);
            string wire = Codec.Print(W);
            foreach (var peer in peers.Values) {
                Check(peer.State != W && peer.State.frame == W.frame && peer.Self != null && Codec.Print(peer.State) == wire,
                      $"snapshot mismatch peer {peer.Id} at {W.frame}");
            }
        }
        public void WaitFor(Func<bool> done, int maxTicks, string reason) {
            while (!done() && maxTicks-- > 0) Host.Tick();
            Check(done(), $"frame={W.frame} timeout: {reason}");
        }
        public void Do(GameSession p, string op, int n = 0, int m = 0, int k = 0) => Send(p, true, op, n, m, k);
        public void No(GameSession p, string op, int n = 0, int m = 0, int k = 0) => Send(p, false, op, n, m, k);
        public void RoomAt(GameSession p, Room room, int slot = 0) => Do(p, "room", (int)room, slot);
        public void Move(GameSession p, float x, float z) {
            // The host deliberately sends no Denied packet for movement. Callers check actual motion.
            p.Input(new Order { op = "move", x = x, z = z });
        }
        void Send(GameSession p, bool expect, string op, int n, int m, int k) {
            // Resolving a stale denial also changes NoticeId. Check the authoritative
            // result for the host and the actual denial packet for loopback guests.
            int refused = denials;
            bool sent = p.Input(new Order { op = op, n = n, m = m, k = k });
            bool accepted = sent && denials == refused;
            Check(accepted == expect, $"frame={W.frame} #{p.Id} {op}({n},{m},{k}) expected={expect} accepted={accepted} {(accepted ? "" : p.Notice)}");
        }
    }
}
