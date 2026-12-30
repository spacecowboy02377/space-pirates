using System;
using UnityEngine;

// Compiled in a separate assembly against both the Windows and editor renderers.
// Deliberately outside Assets: these are the call sites available to Flight.
public static class RuntimeContract
{
    public static readonly Func<string, Color, float, float, Color, Material> Get = Solar.Finish.Get;
    public static readonly Action<Camera> Setup = Solar.LightRig.Setup;
    public static readonly Action<int> SetQuality = Solar.LightRig.SetQuality;
}
