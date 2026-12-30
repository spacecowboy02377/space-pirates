using System;
using System.Linq;
using Solar;

sealed partial class Voyage
{
    // Opposite of the capture path: destroyed ships keep their watches.
    void Watch(int total)
    {
        Do("dock");
        int seed=2600+total;
        var random=new Random(seed);
        int[] designs={2,5,10,24};
        for(int i=4;i<total;i++)
        {
            int id=Join(0,designs[random.Next(4)],3+random.Next(4));
            Require(id>0, "failed to fill control world");
            Leave(nextPeer);
        }
        Require(game.Connections==0 && W.ships.Count==total,"unexpected control fleet");
        Log($"join design/crew seed={seed}, human captains launched then left; host docked");
        int minGold=32,minIron=32,minRivals=total,losses=0,newLives=0,extractions=0;
        int[] last=W.ships.Select(t=>t.id).ToArray();
        bool[] wreck=new bool[total],cool=new bool[W.nodes.Count];
        for (int sec=1;sec<=3600;sec++)
        {
            Advance(Hz);
            Require(W.ships.Count==total && W.ships[0]==S,"control fleet changed size or order");
            int rivals=0,gold=0,iron=0;
            for (int i=1; i<total; i++)
            {
                var t=W.ships[i];
                if (t.Lost() && !wreck[i]) losses++;
                if (!t.Lost() && last[i]!=t.id && wreck[i]) newLives++;
                last[i]=t.id; wreck[i]=t.Lost();
                if (World.Enemy(S,t)) rivals++;
            }
            for (int i=0; i<W.nodes.Count; i++)
            {
                var node=W.nodes[i];
                if (node.cool>0 && !cool[i]) extractions++;
                cool[i]=node.cool>0;
                if (node.owner==0 && !cool[i]) { if(node.gold) gold++; else iron++; }
            }
            minGold=Math.Min(minGold,gold); minIron=Math.Min(minIron,iron);
            if (sec>12) minRivals=Math.Min(minRivals,rivals);
            if (sec%1200==0) Log($"hulls={W.ships.Count}, targetable={rivals}, losses={losses}, AI replacements={newLives}, ore cuts={extractions}, gold free={gold}, iron free={iron}");
        }
        int busy=W.ships.Count(t=>t.Lost());
        Check(newLives>0 && newLives+busy==losses && minRivals>0, "Destruction renews AI opposition", $"min targetable (1 Hz after grace)={minRivals}, AI replacements={newLives}/{losses}, wrecks pending={busy}");
        Check(minGold>0 && minIron>0 && extractions>0,"AI leaves mineable deposits", $"free minima at 1 Hz: gold={minGold}, iron={minIron}, mining completions={extractions}");
        int relief=W.people.Count(p=>p.relief);
        int caretakers=W.ships.Count(t=>t.caretaker);
        int launch=Join(0);
        int enlist=Join(-1);
        Check(launch>0, "New helm available after departed captains' reservations expire", $"before requests: {total} hulls, 1 human, {relief} reservations, {caretakers} caretakers; launch={launch>0}, crew={enlist>0}");
        Finish();
    }
}
