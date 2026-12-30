global using Solar;
global using System.Diagnostics;
global using static Check;
using System.Text.Json;

static class Check
{
    internal static void Need(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    internal static double Ms(long from) => Stopwatch.GetElapsedTime(from).TotalMilliseconds;
    internal static double Round(double value) => Math.Round(value, 3);
    internal static double[] Bounds(IEnumerable<double> values)
    {
        var a = values.Order().ToArray();
        return new[] { a.Min(), a.Average(), a[(int)Math.Ceiling(.50 * a.Length) - 1],
            a[(int)Math.Ceiling(.95 * a.Length) - 1], a[(int)Math.Ceiling(.99 * a.Length) - 1], a.Max() }.Select(Round).ToArray();
    }
}

static class Program
{
    static int Main(string[] args)
    {
        try
        {
            Need(args.Length == 1 && args[0] is "cap" or "battle" or "mirror" or "handoff", "Usage: Armada cap|battle|mirror|handoff");
            if (args[0] == "handoff") return WalkToHelm.Run();
            using var fleet = new Fleet(args[0] == "mirror");
            fleet.Muster();
            var trial = new Turnover(fleet);
            var result = args[0] == "cap" ? trial.Control() : new Battle(fleet, trial).Run();
            fleet.Receipt(result);
            trial.Receipt(result);
            Console.WriteLine(JsonSerializer.Serialize(result));
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
