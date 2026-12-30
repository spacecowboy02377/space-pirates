using System;

namespace Solar {
    // Local to one player's live voyage. Keep values, never references to mutable host state.
    public sealed class ShipLog {
        struct Watch {
            public int player,ship,frame,signal,credits,rank,aboard,kills,job,install,claims,cargo,gold;
            public bool docked,loaded,contractReady,exiled,lost,alive;
        }
        struct Record {
            public int deliveries,contracts,shots,robots,boardings,takedowns;
            public int claims,captures,bounties,salvage,taken,lost,down;
            public string lossTip,downTip;
            public string capture,loot,other,bonus,sale,split,share,empty;
            public int services;
            public long pay,iron,gold;
        }
        struct Window {
            public int iron,gold,captures,salvage,bounties,services,sales,paid,contract,rate;
            public string target;
        }
        struct Hold {public int id,iron;public bool prize;}
        struct Wallet {public int id,credits;}
        // One bounded value snapshot per hull / payable berth. No world objects escape Observe.
        readonly Hold[] holds=new Hold[12];
        readonly Wallet[] crew=new Wallet[12];
        int hands;
        Watch last;
        Record total;
        string[] rows;

        public void Reset(){last=default;total=default;rows=null;hands=0;Array.Clear(holds,0,holds.Length);}
        void Count(ref int counter,int amount=1){counter+=amount;rows=null;}

        public void Observe(World w,Ship s,Hand h){
            if(w==null||s==null||h==null||h.bot||h.id<=0||h.ship!=s.id)return;
            if(h.id!=last.player)Reset();
            int tail=w.events.Count==0?0:w.events[w.events.Count-1].id;
            // Commands can settle between two views of the same simulation frame.
            if(w.frame<last.frame||w.frame==last.frame&&tail<last.signal)return;
            if(last.player!=0&&w.frame==last.frame&&tail==last.signal){
                // Returning emits no signal. A same-frame replay must not put us back aboard.
                if(h.aboard==0)last.aboard=0;
                return;
            }
            int start=w.events.Count;
            while(start>0&&w.events[start-1].id>last.signal)start--;
            // Signal IDs share a sequence with non-events, so gaps in the IDs alone prove nothing.
            bool incomplete=start==0&&w.events.Count>=24;
            if(last.rank!=h.rank||last.exiled!=h.exiled)rows=null;
            if(last.player!=0&&!last.exiled){
                // The hand keeps personal takedowns across an appointment; never inherit hull stats.
                if(h.kills>last.kills)Count(ref total.takedowns,h.kills-last.kills);
                if(h.exiled||Taken(w,s))Count(ref total.taken);
                else if(last.ship==s.id){
                    Service(w,s,h);
                    Signals(w,s,h,start,incomplete);
                    Casualties(s,h);
                }
            }
            Remember(w,s,last.player==0?w.events.Count:start,incomplete);
            var job=Job(w,h.job);
            last=new Watch{player=h.id,ship=s.id,frame=w.frame,signal=Math.Max(tail,last.signal),
                rank=h.rank,aboard=h.aboard,kills=h.kills,claims=s.claims,job=h.job,install=job?.worker==h.id?job.install:0,
                credits=h.credits,cargo=s.cargo,gold=s.gold,docked=s.docked,loaded=s.cargo>0||s.gold>0,exiled=h.exiled,
                contractReady=h.contract!=0&&h.progress>0,lost=s.Lost(),alive=h.hp>0};
        }

        bool Taken(World w,Ship s){
            // An accepted crew changes hulls. Appointments and relaunches are not defeats.
            if(last.ship!=s.id)foreach(var old in w.ships)
                if(old.id==last.ship)return old.mode==Mode.Prize&&old.grantor==s.id;
            return false;
        }

        static Breach Job(World w,int id){
            if(id!=0)foreach(var b in w.holes)if(b.id==id)return b;
            return null;
        }

        void Service(World w,Ship s,Hand h){
            if(h.aboard!=0&&h.aboard!=last.aboard)Count(ref total.boardings);
            // Claims are first settlements only. Salvage and repeat captures are separate outcomes.
            if(s.claims>last.claims)Count(ref total.claims,s.claims-last.claims);
            // A patch signal only starts a job. Count the handoff to a robot, not a cancellation.
            if(last.install!=0&&h.job!=last.job){
                var b=Job(w,last.job);
                if(b!=null&&b.ship==s.id&&b.install==last.install&&b.done>0)Count(ref total.robots);
            }
        }

        const string DockReceipt="Anchorage • repairs and supplies • +";
        const string NoPayout="Service only · no payout";
        const string IronReceipt="Iron secured • dock for ";
        const string ContractReceipt="Contract paid • ";

        void Remember(World w,Ship s,int start,bool incomplete){
            hands=0;
            foreach(var p in w.people)if(p.ship==s.id&&!p.bot&&!p.exiled&&hands<crew.Length)
                crew[hands++]=new Wallet{id=p.id,credits=p.credits};
            // Keep evidence of actual cuts, not an assumption that every non-gold unit is iron.
            for(int i=0;i<w.ships.Count&&i<holds.Length;i++){
                var t=w.ships[i];var old=holds[i];
                int iron=t.cargo==0||t.Lost()||t.mode==Mode.Prize?0:
                    IronHeld(w,t.id,incomplete?default:old,start);
                holds[i]=new Hold{id=t.id,iron=iron<=t.cargo?iron:0,prize=t.mode==Mode.Prize};
            }
        }

        // A cut and a capture may both have happened since the last remote view.
        static int IronHeld(World w,int ship,Hold old,int start){
            int iron=ship==old.id?old.iron:0;
            for(int j=start;j<w.events.Count;j++){
                var e=w.events[j];if(e.ship!=ship||e.text==null)continue;
                if(e.kind=="dock"&&(e.text.StartsWith(DockReceipt,StringComparison.Ordinal)||
                    e.text.Contains(" takes command under ")))iron=0;
                if(e.kind=="ore")iron+=Amount(e.text,IronReceipt);
            }
            return iron;
        }

        void Signals(World w,Ship s,Hand h,int start,bool incomplete){
            var batch=new Window();long earned=(long)h.credits-last.credits;
            bool lastDeferred=false;
            for(int i=start;i<w.events.Count;i++){
                var e=w.events[i];
                if(e.ship!=s.id||e.frame<last.frame||e.frame>w.frame||e.text==null)continue;
                if(e.who==h.id&&e.victim==0&&e.kind is "cannon" or "laser" or "missile" or "bullet")
                    Count(ref total.shots);
                if(e.kind=="ore"){
                    if(e.text.StartsWith("Captured ",StringComparison.Ordinal)){batch.captures++;batch.target=e.text;}
                    else if(e.text.StartsWith("Salvaged ",StringComparison.Ordinal))batch.salvage++;
                    else {batch.iron+=Amount(e.text,IronReceipt);batch.gold+=Amount(e.text,"Gold secured • dock for ");}
                }
                if(e.kind=="cutlass"&&e.who==0&&e.text.StartsWith("Bounty claimed",StringComparison.Ordinal))batch.bounties++;
                // A withheld payout is a visit, not a zero-rate sale. A real sale in the
                // same snapshot still has exactly one base rate to reconcile against wallets.
                if(e.kind=="dock"&&e.text==World.ServiceOnly){
                    Count(ref total.services);lastDeferred=true;
                }else if(e.kind=="dock"&&e.text.StartsWith(DockReceipt,StringComparison.Ordinal)){
                    lastDeferred=false;batch.services++;batch.rate=Amount(e.text,DockReceipt);
                    if(batch.rate>0)batch.sales++;
                }
                if(e.kind=="buy"&&e.who==h.id){
                    if(e.text.StartsWith(ContractReceipt,StringComparison.Ordinal)){
                        batch.paid++;batch.contract+=Amount(e.text,ContractReceipt);
                    }else earned+=Purchase(e.text);
                }
            }
            if(batch.iron>0||batch.gold>0){total.iron+=batch.iron;total.gold+=batch.gold;rows=null;}
            if(batch.salvage>0)Count(ref total.salvage,batch.salvage);
            if(batch.bounties>0)Count(ref total.bounties,batch.bounties);
            // Only infer a missing receipt from a dock edge if service wasn't explicitly deferred.
            bool settled=batch.services>0||!lastDeferred&&!last.docked&&s.docked;
            if(batch.captures>0){
                Count(ref total.captures,batch.captures);
                Capture(w,s,batch,start,incomplete,settled);
            }
            if(settled)Settle(w,s,h,batch,start,incomplete,earned);
            if(lastDeferred)total.empty=NoPayout;
        }

        // A capture signal has a hull name, not an ID. Require an unambiguous prize transition.
        int KnownIron(World w,Ship s,string target,int cargo,int start){
            int iron=-1;
            for(int i=0;i<w.ships.Count&&i<holds.Length;i++){
                var t=w.ships[i];var old=holds[i];
                if(t.mode!=Mode.Prize||t.grantor!=s.id||t.name==null||!target.EndsWith(t.name,StringComparison.Ordinal))continue;
                if(old.id==t.id&&old.prize)continue;
                if(iron>=0)return 0;
                iron=IronHeld(w,t.id,old,start);
            }
            return iron>0&&iron<=cargo?iron:0;
        }

        void Capture(World w,Ship s,Window batch,int start,bool incomplete,bool settled){
            // Prize.Reward / Capture put both bonuses into cargo, never straight into a wallet.
            const int prize=105,bounty=45;
            int first=s.claims-last.claims;
            total.capture="Capture · loot not itemised";total.loot=total.other=total.bonus=null;
            if(incomplete||batch.captures!=1||batch.salvage!=0||first<0||first>1||batch.bounties>first)return;
            int bonus=first*prize+batch.bounties*bounty;
            total.bonus=first==0?"Repeat: no prize or bounty":$"Prize {first*prize} · Bounty {batch.bounties*bounty} cr";
            if(settled)return;
            int cargo=s.cargo-last.cargo-batch.iron-bonus,gold=s.gold-last.gold-batch.gold;
            if(cargo<0||gold<0){total.bonus=null;return;}
            bool dry=cargo==0&&gold==0;
            total.capture=$"{(dry?"Dry capture":"Capture")} +{cargo+gold+bonus} cr to hold";
            if(!dry){
                int iron=KnownIron(w,s,batch.target,cargo,start);
                total.loot=iron>0?$"Loot: Iron {iron} · Gold {gold} cr":$"Loot: Cargo {cargo} · Gold {gold} cr";
                if(iron>0&&iron<cargo)total.other=$"Other cargo {cargo-iron} cr";
            }
        }

        // Anchorage advertises the floor, not the remainder or the number of recipients.
        // Reconcile each observed wallet, removing only that person's purchases and contract.
        int CrewSale(World w,Ship s,int start,int rate){
            int seen=0,extra=0;
            foreach(var p in w.people){
                if(p.ship!=s.id||p.bot||p.exiled)continue;
                if(seen>=hands||crew[seen].id!=p.id)return -1;
                long delta=(long)p.credits-crew[seen].credits;
                for(int i=start;i<w.events.Count;i++){
                    var e=w.events[i];
                    if(e.ship!=s.id||e.who!=p.id||e.kind!="buy"||e.text==null)continue;
                    delta+=Purchase(e.text)-Amount(e.text,ContractReceipt);
                }
                if(delta==rate+1L&&extra==seen)extra++;
                else if(delta!=rate)return -1;
                seen++;
            }
            return seen==hands&&extra<hands?rate*hands+extra:-1;
        }

        void Settle(World w,Ship s,Hand h,Window batch,int start,bool incomplete,long earned){
            Count(ref total.services,Math.Max(1,batch.services));
            int sale=!incomplete&&batch.services==1?CrewSale(w,s,start,batch.rate):-1;
            // An evicted receipt or a zero floor (more hands than credits) can hide a delivery.
            if(batch.sales==0&&(sale>0||last.loaded&&s.cargo==0&&s.gold==0))batch.sales=1;
            if(batch.paid==0&&last.contractReady&&h.contract==0)batch.paid=1;
            total.empty=null;
            if(batch.sales==0&&batch.paid==0){
                // Retain the last actual receipt; make it clear an empty redock did not pay again.
                if(!incomplete&&sale==0&&total.share!=null)total.empty=NoPayout;
                return;
            }
            total.deliveries+=batch.sales;total.contracts+=batch.paid;
            total.pay+=Math.Max(0,earned);
            total.sale=total.split=null;
            if(sale>0){
                int extra=sale%hands;
                total.sale=$"Last sale {sale} cr · {hands} crew";
                total.split=extra==0?$"Crew: {hands} × {batch.rate} cr":
                    $"Crew: {extra}×{batch.rate+1} + {hands-extra}×{batch.rate} cr";
            }else if(batch.sales>0)total.sale="Sale · crew split unconfirmed";
            total.share=incomplete||earned<batch.contract||batch.paid>0&&batch.contract==0?"Pay split unconfirmed":
                $"Your share {earned-batch.contract} · Contract {batch.contract} cr";
            if(total.share.Length>33)total.share=$"You {earned-batch.contract} · Contract {batch.contract} cr";
        }

        // Only completed cuts carry a resource name. Cargo also contains prizes and salvage.
        static int Amount(string text,string prefix){
            if(!text.StartsWith(prefix,StringComparison.Ordinal)||!text.EndsWith(" cr",StringComparison.Ordinal))return 0;
            int value=0;
            for(int i=prefix.Length;i<text.Length-3;i++){
                int digit=text[i]-'0';
                if(digit<0||digit>9||value>(int.MaxValue-digit)/10)return 0;
                value=value*10+digit;
            }
            return value;
        }

        // Even shared fittings debit only the buyer. Undo that debit, not the crew's.
        static int Purchase(string text){
            for(int k=0;k<World.Goods.Length;k++)
                if(text.StartsWith(World.Goods[k],StringComparison.Ordinal))return World.Prices[k];
            return 0;
        }

        void Casualties(Ship s,Hand h){
            if(!last.lost&&s.Lost()){
                Count(ref total.lost);
                total.lossTip=s.mode==Mode.Split?"Hull split: patch the outer skin.":
                    "Air lost: seal leaks, then dock.";
            }
            if(last.alive&&h.hp<=0){
                Count(ref total.down);
                // The snapshot has no cause-of-death field. Give advice, not a guessed killer.
                total.downTip=h.tank<=0?"Empty suit: 2 to refill below.":
                    last.aboard!=0?"Boarding: B to withdraw early.":
                    "Stay beyond cutlass reach: 4.8 m.";
            }
        }

        static int Line(string text)=>text==null?0:1;
        string Role()=>last.exiled?"Awaiting rescue":last.rank==2?"Captain":last.rank==1?"Officer":"Deckhand";

        // Treat the returned rows as read-only. Previously returned arrays remain stable.
        public string[] Summary(){
            if(rows!=null)return rows;
            if(last.player==0)return Array.Empty<string>();
            // Keep ordinary crew rows within the HUD's 33-character compact layout.
            bool mined=total.iron>0||total.gold>0;
            int count=7+(mined?1:0)+(total.services>0?1:0)+(total.taken>0?1:0);
            count+=Line(total.capture)+Line(total.loot)+Line(total.other)+Line(total.bonus);
            count+=Line(total.sale)+Line(total.split)+Line(total.share)+Line(total.empty);
            rows=new string[count+Line(total.lossTip)+Line(total.downTip)];
            int i=0;
            rows[i++]=$"Deliveries {total.deliveries} · Pay {total.pay} cr";
            rows[i++]=$"{Role()} · Contracts {total.contracts}";
            if(mined)rows[i++]=$"Mined: Iron {total.iron} · Gold {total.gold} cr";
            if(total.capture!=null)rows[i++]=total.capture;
            if(total.loot!=null)rows[i++]=total.loot;
            if(total.other!=null)rows[i++]=total.other;
            if(total.bonus!=null)rows[i++]=total.bonus;
            if(total.sale!=null)rows[i++]=total.sale;
            if(total.split!=null)rows[i++]=total.split;
            if(total.share!=null)rows[i++]=total.share;
            if(total.services>0)rows[i++]=$"Service {total.services} · Repairs & supplies";
            if(total.empty!=null)rows[i++]=total.empty;
            rows[i++]=$"You: Shots {total.shots} · Robots {total.robots}";
            rows[i++]=$"Boardings {total.boardings} · Takedowns {total.takedowns}";
            rows[i++]=$"Crew claims {total.claims} · Salvage {total.salvage}";
            rows[i++]=$"Crew: Captures {total.captures} · Bounties {total.bounties}";
            rows[i++]=$"Ships lost {total.lost} · Times down {total.down}";
            if(total.taken>0)rows[i++]=$"Taken {total.taken}×: guard the captain.";
            if(total.lossTip!=null)rows[i++]=total.lossTip;
            if(total.downTip!=null)rows[i]=total.downTip;
            return rows;
        }
    }
}