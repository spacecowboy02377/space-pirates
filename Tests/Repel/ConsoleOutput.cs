// Keep redirected evidence in UTF-8 even on a legacy Windows console codepage.
static class ConsoleOutput {
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Init() => System.Console.OutputEncoding = new System.Text.UTF8Encoding(false);
}
