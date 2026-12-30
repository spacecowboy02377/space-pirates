namespace Solar {
    public enum Touch { None, Up, Down, Battery, Watch, Unmount, Patch, Vendor }
    public readonly struct Prompt {
        public readonly Touch type;
        public readonly int slot;
        public readonly V at;
        public Prompt(Touch type,int slot,V at){this.type=type;this.slot=slot;this.at=at;}
    }
    public sealed partial class World {
        static V Landing(int slot)=>slot==0?new V(0,0,14):slot==1?new V(0,0,-8.55f):slot==2?new V(3.01f,0,0):new V(0,0,-6.52f);
        public Prompt Nearby(Hand h,Ship s){
            if(h==null||s==null||h.hp<=0||h.exiled||s.Lost()||h.job!=0||h.walk!=0||s.mode==Mode.Surrendered)return default;
            if(h.room==Room.Market){int v=Vendor(h);return v<0?default:new Prompt(Touch.Vendor,v,new V((v-1)*7,0,5));}
            if(h.room==Room.Lookout||h.room==Room.Gun)return new Prompt(Touch.Unmount,h.slot,default);
            bool cabin=h.room==Room.Cabin;
            if(!cabin&&h.room!=Room.Deck&&h.room!=Room.Boarding&&h.room!=Room.Underbelly)return default;
            var point=new V(h.x,0,h.z);float best=1.7f;Prompt result=default;
            void Consider(Touch type,int id,V site){
                site.y=0;var distance=(point-site).Length();if(distance>=best)return;
                best=distance;result=new Prompt(type,id,site);
            }
            foreach(var b in holes){
                if(b.worker!=0||b.done!=0||!Accessible(s,h,b))continue;
                var target=h.room==Room.Deck?b.outlet:b.at;
                target.x=Orbit.Clamp(target.x,-3.6f,3.6f);target.z=Orbit.Clamp(target.z,-15,15);
                Consider(Touch.Patch,b.id,target);
            }
            if(result.type!=Touch.None||h.room==Room.Underbelly)return result;
            Consider(cabin?Touch.Up:Touch.Down,0,default);
            if(h.aboard!=0)return result;
            if(cabin){for(int k=0;k<8;k++)Consider(Touch.Battery,k,Seat(Room.Gun,k));}
            else {for(int k=0;k<4;k++)Consider(Touch.Watch,k,Landing(k));}
            // Suppress the nearest blocked pad, not redirect E to an overlapping neighbour.
            if((result.type==Touch.Watch||result.type==Touch.Battery)&&
               !CanRelieve(h,PostOwner(s.id,cabin?Room.Gun:Room.Lookout,result.slot)))return default;
            return result;
        }
        bool Operate(Hand h,Ship s,Order o){
            // Never exchange one action for another on a delayed network input.
            var action=Nearby(h,s);
            if((int)action.type!=o.n||action.slot!=o.m)return false;
            switch(action.type){
                case Touch.Up:return Station(h,s,(int)Room.Deck,0);
                case Touch.Down:return Station(h,s,(int)Room.Cabin,0);
                case Touch.Battery:return Station(h,s,(int)Room.Gun,action.slot);
                case Touch.Watch:return Station(h,s,(int)Room.Lookout,action.slot);
                case Touch.Patch:return Act(h.id,new Order{op="patch",n=action.slot});
                case Touch.Unmount:
                    // Equal local slot numbers on different decks are not the same exit.
                    if(o.k!=0&&o.k!=(int)h.room)return false;
                    bool watch=h.room==Room.Lookout;
                    V exit=watch?Landing(h.slot):Seat(Room.Gun,h.slot);
                    if(!Station(h,s,(int)(watch?Room.Deck:Room.Cabin),0))return false;
                    h.x=exit.x;h.z=exit.z;return true;
                default:return false;
            }
        }
    }
}
