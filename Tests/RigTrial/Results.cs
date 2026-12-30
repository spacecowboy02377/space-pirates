using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

static partial class Bench {
    static readonly StringBuilder Report = new StringBuilder();
    static readonly Dictionary<string,StringBuilder> Tables = new Dictionary<string,StringBuilder>();
    static StringBuilder Table(string name, string header) {
        var text = new StringBuilder().AppendLine(header);
        Tables.Add(name+".csv", text);
        return text;
    }
    static void Line(string line = "") {
        Console.WriteLine(line);
        Report.AppendLine(line);
    }
    static void Save() {
        // Deliberately refuse arbitrary output directories (including custom bin roots).
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../.."));
        Check(File.Exists(Path.Combine(root,"Tests","RigTrial","RigTrial.csproj")),"Run in the default RigTrial build tree");
        var destination = Directory.CreateDirectory(Path.Combine(root,"Evidence","RigTrial")).FullName;
        Tables.Add("Results.md",Report);
        foreach (var pair in Tables) File.WriteAllText(Path.Combine(destination,pair.Key),pair.Value.ToString().Replace("\r\n","\n"));
    }
}
