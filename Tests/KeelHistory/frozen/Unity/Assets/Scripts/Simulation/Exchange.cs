using System;
using System.Collections.Generic;
using static Solar.Orbit;
using static System.MathF;
namespace Solar {
    [Serializable] public sealed class Deposit {
        public int id,duration,worth,owner;public float cool,progress;public V p;public bool gold;
        public float Radius()=>5+.15f*duration;
        public bool ClaimedByOther(Ship s)=>owner!=0&&owner!=s.id;
    }
    [Serializable] public sealed class RefitBackers {
        public int ship,captain,crew;
    }
    public sealed partial class World {
        public List<Deposit> nodes=new List<Deposit>();
        public List<RefitBackers> refitBackers=new List<RefitBackers>();
        static readonly int StartingPay=new Hand().credits;
        public static readonly string[] Goods={"Keel crawlway","Hull plating","Foil weave","Coil upgrade","Pressure suit","Arc cutlass","Officer sidearm"};
        public static readonly int[] Prices={155,110,135,165,85,100,120};
        public void SeedBelt(){
            if(nodes.Count!=0)return;
            for(int i=0;i<32;i++){
                int size=i==0?0:(i*7)%6;bool gold=i%3==1;
                V p=i==0?Point(.105f,Radius,.033f):i==1?Point(.255f,1260,-.112f):Point(.09f+i*.19635f,Radius+Sin(i*1.8f)*116,.24f*Sin(i*2.45f));
                nodes.Add(new Deposit{id=++serial,duration=10+size*10,worth=(gold?142:84)+43*size,p=p,gold=gold});
            }
        }
        public static float MiningStop(Ship s,Deposit n){
            // Outward-rounded mesh radii, with two metres of working space. Even
            // Shearwater at the largest lode must finish within the 54 m tether.
            float reach=s.design==10?38:s.design==5?28:s.design==2?31:30;
            return Min(53,reach+2+n.Radius());
        }
        partial void ResourceDestination(Ship s,int id,ref V point,ref float stop,ref bool valid){
            var n=nodes.Find(x=>x.id==id&&x.cool<=0);if(n==null)return;
            point=n.p;stop=MiningStop(s,n);valid=true;
        }
        public static int Vendor(Hand p){
            if(p.room!=Room.Market||p.z<2)return -1;
            // Compare the authored edges directly: 9.8f - 7 and 7 - 4.2f both round above 2.8f.
            float x=Abs(p.x);
            return x<=2.8f?1:x>=4.2f&&x<=9.8f?(p.x<0?0:2):-1;
        }
        public static int Level(Hand p,Ship s,int i)=>i==0?(s.crawl?1:0):i==1?s.plates:i==2?s.rig:i==3?s.level:i==4?p.kit:i==5?p.blade:p.gun;
        static bool StockHull(Ship s)=>!s.crawl&&s.plates==0&&s.rig==0&&s.level==0;
        // Funding only: the stall, rank and level checks belong to PurchaseBlock.
        public static bool CanFundRefit(World w,Hand h,Ship s,int item){
            if(w==null||h==null||s==null||h.ship!=s.id||item<0||item>=4||h.credits<Prices[item])return false;
            var backers=w.refitBackers?.Find(x=>x.ship==s.id);
            if(StockHull(s)||backers!=null&&(h.id==backers.crew||h.id==backers.captain))return true;
            if(h.rank==2&&(backers==null||backers.captain==0))return true;
            // Personal gear spends sign-on pay first. Only the unspent balance is reserved.
            int personal=h.kit*Prices[4]+h.blade*Prices[5]+h.gun*Prices[6];
            return h.credits-Math.Max(0,StartingPay-personal)>=Prices[item];
        }
        internal const string OfficerGearOnly="Officer only",CaptainCutter="Close to 54 m • ask the captain";
        internal const string CaptainDock="Only the captain can dock",CaptainCastOff="Only the captain can cast off";
        public static string PurchaseBlock(World w,Hand h,Ship s,int item){
            if(item<0||item>=Prices.Length)return "Not stocked";
            if(!s.docked||h.aboard!=0||Vendor(h)!=(item<4?0:1))return item<4?"Shipwright":"Armourer";
            if(item==6&&h.rank==0)return OfficerGearOnly;
            if(Level(h,s,item)>=(item==0?1:3))return "Fitted";
            if(h.credits<Prices[item])return "Need "+Prices[item]+" cr";
            return item<4&&!CanFundRefit(w,h,s,item)?"Earn at sea":"";
        }
        public static string MiningBlock(Hand h,Ship s,Deposit n){
            if(h.aboard!=0||h.room==Room.Boarding)return "Return to your ship to operate the cutter";
            if(s.docked)return "Cast off before mining";
            if(s.mode!=Mode.Sailing)return "Restore the ship before mining";
            if(h.job!=0)return "Finish deploying the repair robot first";
            if(h.mine!=0)return "";
            if(n==null)return "N selects a deposit";
            if(n.cool>0)return "Deposit recharging • N for fresh ore";
            if(n.ClaimedByOther(s))return "Already claimed by another crew • N for fresh ore";
            if(V.Distance(n.p,s.p)>54){
                if(s.leader!=0&&s.order!=0)return "Close to 54 m • under flagship orders";
                if(h.rank!=2)return CaptainCutter;
                if(!Helm(h,s))return "Close to 54 m • take the helm";
                return s.nav==n.id?"Pilot closing to 54 m":"Close to 54 m • Enter to set course";
            }
            if(s.v.Length()>8)return "Slow to 8 m/s or less to start mining";
            return "";
        }
        // The first fitter and one buying captain can commit their own starting purses.
        // Neither rejoining nor passing the helm grants another purse to the same hull.
        void BackRefit(Hand h,Ship s){
            if(h.rank!=2&&!StockHull(s))return;
            refitBackers.RemoveAll(x=>Find(x.ship)==null);
            var backers=refitBackers.Find(x=>x.ship==s.id);
            if(backers==null){backers=new RefitBackers{ship=s.id};refitBackers.Add(backers);}
            if(h.rank!=2)backers.crew=h.id;
            else if(backers.captain==0)backers.captain=h.id;
        }
        partial void PortOrder(Hand h,Ship s,Order o,ref bool accepted){
            if(h.aboard!=0)return;
            if(o.op=="dock"){accepted=Dock(h,s);return;}
            if(o.op=="mine"){
                var n=nodes.Find(x=>x.id==o.n);
                if(MiningBlock(h,s,n)!="")return;
                if(h.mine!=0){h.mine=0;accepted=true;return;}
                h.mine=n.id;n.owner=s.id;Say(s,"ore",n.gold?"Siphoning gold":"Cutting iron");accepted=true;return;
            }
            if(!s.docked||h.room!=Room.Market)return;
            int item=o.n;
            if(o.op=="quest"&&CanSignContract(h,s,item)){
                bool swap=h.contract!=0;h.contract=item;h.progress=0;
                Say(s,"buy",swap?"Prize exchanged for "+(item==1?"iron":"gold")+" • no payout":"Contract signed",h.id);
                accepted=true;return;
            }
            if(o.op=="buy"&&PurchaseBlock(this,h,s,item)==""){
                if(item<4)BackRefit(h,s);
                switch(item){case 0:s.crawl=true;break;case 1:s.plates++;break;case 2:s.rig++;break;case 3:s.level++;break;case 4:h.kit++;break;case 5:h.blade++;break;case 6:h.gun++;break;}
                h.credits-=Prices[item];Say(s,"buy",Goods[item]+" fitted",h.id);accepted=true;
            }
        }
        const int ContractReward=175;
        public const string ServiceOnly="Anchorage • check hold and payout • service only";
        static bool ContractDue(Hand p)=>p.contract!=0&&p.progress>0;
        static long DockBalance(Hand p,int share,bool extra)=>(long)p.credits+share+(extra?1:0)+(ContractDue(p)?ContractReward:0);
        // Validate every payable berth in the same order as the split, before changing any wallet.
        public bool SettlementReady(Ship s,out int share,out int remainder){
            share=remainder=0;
            long money=(long)s.cargo+s.gold;
            if(s.cargo<0||s.gold<0||money>int.MaxValue)return false;
            int crew=0;bool reserved=false;
            foreach(var p in people){
                if(p.ship!=s.id||!p.HoldsBerth())continue;
                if(!p.bot&&!p.exiled)crew++;
                else reserved=true;
            }
            // Independent NPC traders unload normally. Never discard a fleet or returning crew's cargo.
            if(crew==0)return money==0||s.ai&&s.leader==0&&!reserved;
            int each=(int)money/crew,extra=(int)money%crew,i=0;
            foreach(var p in people){
                if(p.ship!=s.id||p.bot||p.exiled)continue;
                if(p.credits<0||p.contract<0||p.contract>3||p.progress<0||DockBalance(p,each,i++<extra)>int.MaxValue)return false;
            }
            share=each;remainder=extra;
            return true;
        }
        bool NeedsService(Ship s){
            if(s.ammo!=70||s.flares!=6||s.hull!=100||s.air!=100||s.pressure!=100)return true;
            foreach(var b in holes)if(b.ship==s.id)return true;
            foreach(var p in people)if(p.ship==s.id&&!p.exiled&&(p.hp<p.MaxHealth()||p.tank<p.TankSize()))return true;
            return false;
        }
        public string DockBlock(Hand h,Ship s){
            if(h.ship!=s.id||h.rank!=2||h.exiled)return s.docked?CaptainCastOff:CaptainDock;
            if(h.hp<=0)return "Recovering in the medbay";
            if(h.aboard!=0)return "Return from boarding first";
            bool away=false;
            foreach(var p in people){
                if(p.aboard==s.id)return "Repel the boarders before docking";
                if(p.ship==s.id&&p.aboard!=0)away=true;
            }
            if(away)return "Recall your away team before docking";
            if(s.combat>0)return "Port closed until combat ends";
            if(s.mode!=Mode.Sailing)return "Restore engines and structure first";
            if(!s.docked&&h.room!=Room.Helm)return "Take the helm to dock";
            if(!(V.Distance(s.p,Port())<=99))return "Outside 99 m • close on Anchorage";
            // A full hold keeps the independent watch calling. Don't renew its grace every six ticks.
            if(!s.docked&&h.bot&&s.leader==0&&s.nav==-1&&!NeedsService(s)&&!SettlementReady(s,out _,out _))
                return "Already serviced • payout on hold";
            return "";
        }
        public bool Dock(Hand h,Ship s){
            if(DockBlock(h,s)!="")return false;
            if(s.docked){
                s.docked=false;s.protection=6;
                foreach(var p in people)if(p.ship==s.id&&p.room==Room.Market)Station(p,s,0,0);
                Station(h,s,1,0);Say(s,"dock","Clear of Anchorage");return true;
            }
            bool settle=SettlementReady(s,out int share,out int remainder);
            if(s.leader!=0&&s.order==-1)s.order=0; // A manual berth also fulfils the return order.
            s.docked=true;s.nav=0;s.focus=s.lastHit=0;s.v=default;s.throttle=s.pitch=0;s.hull=s.air=s.pressure=100;s.ammo=70;s.flares=6;
            int i=0;
            foreach(var p in people){
                if(p.ship!=s.id||p.exiled)continue;
                StopJob(p);p.tank=p.TankSize();p.hp=p.MaxHealth();p.respawn=0;
                if(p.bot||!settle)continue;
                p.credits=(int)DockBalance(p,share,i++<remainder);
                if(ContractDue(p)){p.contract=p.progress=0;Say(s,"buy","Contract paid • "+ContractReward+" cr",p.id);}
            }
            holes.RemoveAll(b=>b.ship==s.id);
            if(settle)s.gold=s.cargo=0;
            Say(s,"dock",settle?"Anchorage • repairs and supplies • +"+share+" cr":ServiceOnly);return true;
        }
        void Extract(){
            foreach(var n in nodes){
                if(n.cool>0){n.cool=Max(0,n.cool-Dt);continue;}
                if(n.owner==0)continue;
                var s=Find(n.owner);int count=0;
                if(s!=null&&s.mode==Mode.Sailing&&!s.docked&&V.Distance(n.p,s.p)<=54&&s.v.Length()<9)
                    foreach(var p in people)if(p.ship==n.owner&&p.mine==n.id&&p.hp>0)count++;
                if(count==0){n.progress=0;n.owner=0;foreach(var p in people)if(p.mine==n.id)p.mine=0;continue;}
                // Round-trip whole ticks through the public seconds field so restored cuts need no second clock.
                const int hz=30;
                int ticks=(int)Round(n.progress*hz)+1;
                n.progress=ticks/(float)hz;if(ticks<n.duration*hz)continue;
                if(n.gold)s.gold+=n.worth;else s.cargo+=n.worth;
                foreach(var p in people)if(p.ship==s.id){if(p.mine==n.id)p.mine=0;if(p.contract==(n.gold?2:1))p.progress++;}
                // Motion already ran. Retire every approach before a cancel can inherit pilot thrust.
                n.progress=0;n.owner=0;n.cool=90;RetireDestination(n.id);
                Say(s,"ore",(n.gold?"Gold":"Iron")+" secured • dock for "+n.worth+" cr");
            }
        }
    }
}
