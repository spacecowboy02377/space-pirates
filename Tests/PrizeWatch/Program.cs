using System;

static class Program {
    static int Main(string[] args) {
        try {
            return Watch.Runs(args);
        } catch (Exception e) {
            Console.WriteLine("FAIL " + e);
            return 1;
        }
    }
}
