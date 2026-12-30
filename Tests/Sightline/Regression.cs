// Invoke existing tests without changing their assertions, entry points or build trees.
using System;
using System.Reflection;

static class Regression {
    static object Run(Type suite,string method="Main")=>
        suite.GetMethod(method,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
    static int Main(string[] args){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        if(args.Length>0&&args[0]=="layout"){Run(typeof(Audit));return 0;}
        if(args.Length>0){Run(typeof(Packets));return 0;}
        Run(typeof(GunneryTests));Run(typeof(DeckChecks),"Sights");
        return (int)Run(typeof(ArcSafety));
    }
}
