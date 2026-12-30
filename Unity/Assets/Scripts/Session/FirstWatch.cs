namespace Solar {
    // Optional, local HUD advice. Only observe the same snapshot as the command strip.
    public sealed class FirstWatch {
        int delivery,boarded;
        bool complete;

        public void Reset(){delivery=boarded=0;complete=false;}

        public string Hint(World w,Ship s,Hand h,Readout r){
            if(complete||w==null||s==null||h==null||r==null)return "";
            if(h.ship!=s.id||h.rank!=2||h.bot||h.exiled||h.hp<=0||h.rebel)return "";
            if(s.mode!=Mode.Sailing||h.walk!=0||h.job!=0||r.leaks!=0||s.leader!=0&&s.order!=0)return "";
            foreach(var p in w.people){
                if(!p.bot&&p.id!=h.id)return "";
                if(p.aboard==s.id||p.ship==s.id&&p.aboard!=0&&p!=h)return "";
            }
            if(h.aboard!=0)return w.raiders?OnBoard(w,h,r):"";
            if(h.Outside()||r.foe!=0)return "";
            if(!s.docked&&h.mine==0&&!string.IsNullOrEmpty(r.warning))return "";
            if(!w.raiders&&h.contract>1)return "";
            if(h.mine!=0)return Cutting(w,s,h);
            if(w.raiders){
                if(boarded!=0&&w.Find(boarded)?.Faction()==s.Faction()){
                    complete=true;
                    return "";
                }
                // A signed run can coexist with a raid. Leave the route to the
                // navigator until the captain actually chooses a fight again.
                int target=s.nav!=0?s.nav:r.locked;
                if(h.progress>0||s.nav==-1||s.nav!=0&&s.nav!=r.locked)return "";
                if((h.contract==1||h.contract==2)&&(s.docked||w.nodes.Exists(n=>n.id==target)))return "";
            }else if(s.nav!=0&&s.nav!=-1&&(h.contract==0||h.progress>0))return "";
            if(!s.docked&&h.room!=Room.Helm){
                if(w.raiders)return "1 to take the helm for the boarding run.";
                return h.contract==1&&h.progress==0&&s.nav!=-1?"1 to take the helm for the iron run.":"1 to take the helm for Anchorage.";
            }
            return w.raiders?Raid(w,s,h,r):Shipment(w,s,h,r);
        }

        static string Cutting(World w,Ship s,Hand h){
            if(s.nav!=0&&s.nav!=h.mine)return "Leaving the 54 m tether cancels this cut.";
            var node=w.nodes.Find(n=>n.id==h.mine);
            if(!PilotBook.Available(node,s)||!PilotBook.Cutting(w,s,node))return "";
            if(h.progress==0&&h.contract==1&&node.gold)return "Gold won't count for Iron run. M cancels this cut.";
            if(h.progress==0&&h.contract==2&&!node.gold)return "Iron won't count for Gold run. M cancels this cut.";
            return PilotBook.SafeCut(w,s,node.duration-node.progress)?"Watch the cutter bar. M again cancels the cut.":"";
        }

        string Shipment(World w,Ship s,Hand h,Readout r){
            // Cargo may be loot. Only an observed Iron run can earn a receipt.
            if(h.contract==1&&h.progress>0)delivery=s.id;
            else if(delivery!=0&&delivery==s.id){
                if(s.docked&&h.contract==0)return "Iron run paid. O to cast off whenever you're ready.";
                complete=true;
                return "";
            }
            if(s.docked)return Market(h,r);
            if(h.contract==0||h.progress>0)return Home(s,h);
            return Iron(w,s,r);
        }

        string OnBoard(World w,Hand h,Readout r){
            boarded=h.aboard;
            var target=w.Find(boarded);
            if(target==null||target.mode==Mode.Surrendered)return "";
            if(h.tank<6)return h.Outside()
                ?"2 to refill your suit below deck before fighting on."
                :"Let the suit refill before going back on deck.";
            if(h.delay>0)return "";
            var captain=w.Captain(boarded);
            if(captain==null||captain.hp<=0)return "";
            if(World.Layer(h)!=World.Layer(captain))return World.Layer(captain)==0
                ?"2 to reach the enemy captain below deck."
                :"3 to reach the enemy captain on the top deck.";
            if(r.foe!=captain.id)return r.tab==5
                ?"Select the rival captain under Hostiles."
                :"J to select the rival captain in Crew.";
            return "F to fire your sidearm at their captain.";
        }

        string Raid(World w,Ship s,Hand h,Readout r){
            if(s.docked)return "O to cast off for your first boarding action.";
            var t=w.Find(r.locked);
            if(!World.Enemy(s,t)||t.mode==Mode.Prize){
                foreach(var rival in w.ships)
                    if(World.Enemy(s,rival)&&rival.mode!=Mode.Prize)return "T to target a rival ship.";
                return "";
            }
            if(w.CanBoard(s,t))return h.tank<6
                ?"Let your suit refill at the helm before boarding."
                :"B to board before their repair crew restores power.";
            if(t.mode==Mode.Drifting)return s.nav==t.id
                ?"Let the pilot close to under 64 m. Keep your guns silent."
                :"Enter to approach the disabled ship. Get inside 64 m.";
            return t.mode==Mode.Sailing?Disable(w,s,t,r):"";
        }

        static string Disable(World w,Ship s,Ship t,Readout r){
            if(V.Distance(s.p,t.p)>200||!World.Sight(s.p,t.p))return s.nav==t.id
                ?"Let the pilot close to 200 m for a clear lance shot."
                :"Enter to close to 200 m for a shot at their drive.";
            if(s.focus==t.id&&r.secondaryKey=="hold:"+t.id)return "F to hold fire. Save the hull for boarding.";
            if(r.zone!=(int)Area.Drive)return r.tab==3
                ?"Choose Ion drive under Focus to disable their engines."
                :"K for Gunnery. Target the Ion drive to disable the ship.";
            if(t.shield>0)return "Wait for their interception screen to drop before firing.";
            if(s.special>0){
                foreach(var shot in w.shots)if(shot.owner==s.id&&shot.target==t.id&&shot.kind==4)
                    return "Hold fire and watch for the rival to drift.";
                return "The lance is recharging. Line up a shot at their stern.";
            }
            return "Space to fire the storm lance once. Hold the broadside.";
        }

        static string Iron(World w,Ship s,Readout r){
            if(s.nav==-1)return ""; // An intentional return need not cancel a pending job.
            int id=s.nav!=0?s.nav:r.locked;
            var target=w.nodes.Find(n=>n.id==id);
            if(target!=null&&!target.gold&&PilotBook.Available(target,s)){
                if(r.locked!=id)return "On course for iron #"+id+". Select it before mining.";
                if(PilotBook.Cutting(w,s,target))return "";
                if(s.nav!=0)return "Let the pilot brake within 54 m. Steering cancels the course.";
                if(V.Distance(s.p,target.p)>54)return "Enter to set a course for the selected iron deposit.";
                if(!PilotBook.SafeCut(w,s,target.duration))return "";
                return PilotBook.Holding(w,s,target)?"M to mine iron. Keep the ship still."
                                                  :"C to brake. Start the cut at 8 m/s or less.";
            }
            if(s.nav!=0&&target==null)return ""; // Ship intercept, not an ore run.
            var iron=PilotBook.Nearest(w,s,false);
            if(iron==null)return "No free iron yet. Check the Chart when a deposit reopens.";
            if(PilotBook.Claimed(target,s))return "Deposit claimed. Chart: select Iron #"+iron.id+" and replot.";
            if(s.nav!=0)return "Chart: select Iron #"+iron.id+" and replot for the Iron run.";
            if(r.tab==1)return "Choose Iron · "+iron.id+" under Deposits on the Chart.";
            // Match Instruments.Ore: N skips other crews' claims but includes gold.
            Deposit nearest=null;
            float distance=float.PositiveInfinity;
            foreach(var n in w.nodes){
                if(n.cool>0||n.ClaimedByOther(s))continue;
                float d=V.Distance(n.p,s.p);
                if(d<distance){distance=d;nearest=n;}
            }
            return iron==nearest?"N to select the nearest deposit: iron.":"Tab for the Chart. Choose an iron deposit, not gold.";
        }

        static string Home(Ship s,Hand h){
            if(V.Distance(s.p,Orbit.Port())>99)return s.nav==-1
                ?"Let the pilot bring you within 99 m of Anchorage."
                :"P to sail back to Anchorage.";
            if(s.combat>0)return "Stay near Anchorage until the combat lock clears.";
            return h.contract==0?"O to dock at Anchorage for your first iron contract."
                                :"O to dock and collect the Iron run payment.";
        }

        static string Market(Hand h,Readout r){
            if(h.contract==1)return "O to cast off. Your next stop is an iron deposit.";
            if(h.room!=Room.Market)return "G to enter the market and meet the factor.";
            if(h.z<2)return "W to walk forward to the stalls. The factor is on the right.";
            if(World.Vendor(h)!=2)return h.x>7?"A to step left to the factor.":"D to move right to the factor.";
            return r.tab==6?"Choose Iron run in Trade to sign the contract.":"E to open Trade at the factor.";
        }
    }
}