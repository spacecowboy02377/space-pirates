using System;
namespace Solar {
    public static class Explain {
        const string CaptainSteers="Only the captain steers",CaptainCourse="Only the captain can set a course or brake";
        const string CaptainRelease="Flagship orders • only your captain can steer after release";
        internal static bool RankClears(Hand h,string reason)=>h.rank>0&&reason==World.OfficerGearOnly||
            h.rank==2&&!h.exiled&&(reason==CaptainSteers||reason==CaptainCourse||reason==CaptainRelease||
                reason==World.CaptainDock||reason==World.CaptainCastOff||reason==World.CaptainCutter);
        internal const string Recharging="Deposit recharging • N for fresh ore";
        internal const string FieldBusy="Intercept recharging • check K for remaining time";
        internal const string FieldDry="No flares • dock to resupply";
        internal const string NeedLookout="Take a lookout • 5 for countermeasures";
        internal const string Reload="Reloading",Charge="Storm lance charging",Recover="Recovering";
        internal const string FireLimit="Fire limit",WaitForShot=FireLimit+" • wait for a shot to clear";
        internal static bool FieldRefusal(string text)=>text==FieldBusy||text==FieldDry||text==NeedLookout;
        public static string Denied(World state,Hand h,Order o){
            if(h==null||o==null)return "Awaiting berth";
            var s=state.Find(h.ship);if(s==null)return "Ship not available";
            if(s.Lost())return "Wait five seconds after the loss to relaunch";
            if(h.hp<=0)return "Recovering in the medbay";
            if(s.leader!=0&&s.order!=0&&(o.op=="brake"||o.op=="course"))
                return h.rank==2?"Flagship course • ask the flagship to release your helm":CaptainRelease;
            switch(o.op){
                case "use":return "Station occupied or no longer in reach";
                case "room":return h.aboard!=0?"Return to your ship first":o.n==(int)Room.Helm&&h.rank!=2?CaptainSteers:o.n==5?"Dock before entering the market":"Station occupied or inaccessible";
                case "dock":
                    string gate=state.DockBlock(h,s);
                    return gate==""?"Dock state changed • try again":gate;
                case "course":
                    // The deposit may empty between a pilot's last snapshot and this order.
                    if(state.nodes.Exists(n=>n.id==o.n&&n.cool>0))return Recharging;
                    goto case "brake";
                case "brake":return h.rank!=2?CaptainCourse:s.docked?"Cast off before setting a course":"Take the helm and check the destination";
                case "focus":return o.k==World.HoldFire?"Fire order changed • check Gunnery":"Captains can direct fire at a visible hostile under sail";
                case "mine":
                    string reason=World.MiningBlock(h,s,state.nodes.Find(x=>x.id==o.n));
                    return reason==""?"Cutter unavailable":reason;
                case "patch":
                    if(state.holes.Exists(b=>b.ship==s.id&&b.id==o.n&&(b.worker!=0||b.done!=0||state.people.Exists(q=>q.walk==b.id))))
                        return "Repair already claimed • choose another breach";
                    return "Check access • cabin for leaks, outside for skin, rig and drive";
                case "special":
                    if(s.special>0)return Charge;
                    return state.AtShotLimit&&World.Helm(h,s)?WaitForShot:"Fire at the helm • clear shot within 510 m";
                case "fire":
                    if(state.PostDelay(s,h)>0)return Reload;
                    if(s.ammo<1)return "Magazine empty • restock at Anchorage";
                    if(state.AtShotLimit&&(h.room==Room.Gun||h.room==Room.Lookout))return WaitForShot;
                    return h.room==Room.Lookout?"Lookout guns • 110 m range":"Face that gun port toward a visible enemy within 510 m";
                case "spot":return "Mark a visible hostile within 750 m at a lookout";
                case "flare":return h.room!=Room.Lookout?NeedLookout:s.flares<=0?FieldDry:FieldBusy;
                case "buy":
                    string block=World.PurchaseBlock(state,h,s,o.n);
                    if(block=="Shipwright")return "Visit the shipwright • left stall";
                    if(block=="Armourer")return "Visit the armourer • centre stall";
                    return block=="Earn at sea"?"Sign-on pay reserved for gear • earn credits at sea":block==""?"Fitting unavailable":block;
                case "quest":
                    if(!s.docked||World.Vendor(h)!=2)return "Visit the factor • right stall";
                    if(h.progress>0&&!state.SettlementReady(s,out _,out _))return World.ServiceOnly;
                    if(h.progress>0)return "Dock to collect the signed contract";
                    if(h.contract==3&&state.HasPrizeOpponent(s))return "An eligible prize is still at sea";
                    return "Finish the current contract first";
                case "board":return "Disable their ship • close to 64 m • board from a working ship";
                case "strike":return h.delay>0?Recover:"Close to blade range or use a ranked sidearm";
                case "appoint":return "Select a living loyal crew member and a captured prize";
                case "yield":return "Only a boarded, disabled captain can surrender";
                case "accept":case "execute":return "Board a surrendered ship • combined crew limit 12";
                case "relaunch":return "Ship still afloat";
                default:return "Order unavailable at this station";
            }
        }
    }
}
