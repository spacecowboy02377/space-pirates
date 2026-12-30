using System.Globalization;

namespace Solar {
    // Presentation only. Always lead with the complete public session ID, even
    // before a namesake arrives. A relief bot is not the returning player.
    // Null preserves callers' Free/ore/port fallbacks. Zero cells means ID only.
    public static class Callsigns {
        public static string Pirate(Hand hand,int cells=18){
            if(hand==null)return null;
            return Fit(Tag(hand.id),hand.name,cells);
        }
        static string Tag(long id)=>id<0?"B"+(-id).ToString(CultureInfo.InvariantCulture):"P"+id.ToString(CultureInfo.InvariantCulture);
        // Keep the simulation's signal unmodified; ShipLog accounts for the actual split.
        const string Service="Anchorage • repairs and supplies • +";
        public static string SignalText(Signal e){
            if(e.who!=0&&e.victim!=0&&(e.kind=="bullet"||e.kind=="cutlass")){
                string from=Tag(e.who),to=Tag(e.victim);
                string hit=Cells(e.text)+from.Length+to.Length+2<=30?e.text:"hit";
                return from+" "+hit+" "+to;
            }
            if(e.kind=="buy"&&e.who>0)return Tag(e.who)+" · "+e.text;
            if(e.kind=="dock"&&e.text.StartsWith(Service,System.StringComparison.Ordinal))
                return "Base "+e.text.Substring(Service.Length)+" · see Voyage log";
            return e.text;
        }
        public static string Vessel(Ship ship,int cells=20){
            if(ship==null)return null;
            string tag="#"+ship.id.ToString(CultureInfo.InvariantCulture);
            string name=ship.name;
            if(name=="Secondhand Ghost"&&tag.Length+1+name.Length>cells)name="Ghost";
            return Fit(tag,name,cells);
        }
        // Conservative display budget for the narrow tray and mono deck plates.
        // GameSession.Clean provides BMP letters, digits, spaces, '-' and '_'.
        static int Cost(char c)=>c!='…'&&(c>127||"DHMNQWmw".IndexOf(c)>=0)?2:1;
        public static int Cells(string label){
            int width=0;
            foreach(char c in label)width+=Cost(c);
            return width;
        }
        static string Fit(string tag,string name,int cells){
            if(string.IsNullOrEmpty(name)||cells<=tag.Length+1)return tag;
            int room=cells-tag.Length-1;
            if(Cells(name)<=room)return tag+" "+name;
            int n=0;
            // The ellipsis takes the last cell. Shorten the name, never the tag.
            while(n<name.Length&&room>Cost(name[n]))room-=Cost(name[n++]);
            return n==0?tag:tag+" "+name.Substring(0,n).TrimEnd()+"…";
        }
    }
}
