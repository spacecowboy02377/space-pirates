// The Web SDK's ordinary usings are absent under a direct SDK compiler.
// Write them into Bridge.cs only in the compile directory. No game saves are linked.
using System;
namespace Solar {
    sealed class SoloSlot : IDisposable {
        public SoloSlot(string path,int design)=>throw new Exception("Drill opened a save slot");
        public Ledger Load(bool fresh,out bool recovered)=>throw new Exception("Drill read a save");
        public Ledger Load(bool fresh,out bool recovered,Func<string> legacy)=>throw new Exception("Drill imported a save");
        public bool SaveAtPort(Hand h,Ship s)=>throw new Exception("Drill wrote a save");
        public void Dispose()=>throw new Exception("Unexpected save lease");
    }
}
