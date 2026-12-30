// Run the original suit and watch checks without the browser input or wall-clock runner.
static partial class Checks {
    internal static int RunLifeChecks() {
        for (int tier=0;tier<=3;tier++) Life(tier);
        foreach (var failure in failures) Console.Error.WriteLine("FAIL "+failure);
        if (failures.Count!=0) return 1;
        Console.WriteLine("PASS FrameTime.Life: four suit deadlines, HP and watch handoff clocks");
        return 0;
    }
}
static class OnlyLife { static int Main()=>Checks.RunLifeChecks(); }
