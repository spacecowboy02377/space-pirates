using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// This standalone Mono process has no Unity engine. Supply only the missing native inputs
// needed for managed settings. No patches, IL edits, Unity executable or player profile.
static class Managed {
    public const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    public const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    [DllImport("mono-2.0-sgen.dll", CallingConvention=CallingConvention.Cdecl)]
    static extern void mono_add_internal_call(string name, IntPtr fn);
    delegate void Construct(IntPtr obj);
    delegate int IntResult(IntPtr obj);
    delegate int Exists(int id);
    delegate void Matrix(IntPtr obj, out Matrix4x4 matrix);
    delegate int Flag();
    delegate IntPtr Asset();
    delegate IntPtr Curve(IntPtr keys);
    static readonly Curve unusedExposureCurve = keys => IntPtr.Zero;
    static readonly Construct create = obj => {};
    static int ids;
    static readonly IntResult propertyId = unused => ++ids;
    static readonly IntResult game = obj => (int) CameraType.Game;
    static readonly IntResult unusedCachedShadow = obj => (int)LightShadows.None;
    static readonly Exists missing = id => 0;
    static readonly Matrix projection = (IntPtr obj, out Matrix4x4 matrix) => matrix = Matrix4x4.identity;
    static readonly Flag device = () => (int)GraphicsDeviceType.Direct3D11;
    static readonly Flag asyncCompute = () => 1;
    static readonly Asset noGraphicsDevice = () => IntPtr.Zero;
    static void Bind(Type type, string method, Delegate input) {
        var api = type.GetMethod(method, Private | Static | BindingFlags.Public);
        if (api == null || (api.MethodImplementationFlags & MethodImplAttributes.InternalCall) == 0)
            throw new MissingMethodException(type.Name, method);
        mono_add_internal_call(type.FullName+"::"+method, Marshal.GetFunctionPointerForDelegate(input));
    }
    public static void Install() {
        // Fixed exposure doesn't sample its automatic metering curves.
        Bind(typeof(AnimationCurve), "Internal_Create", unusedExposureCurve);
        Bind(typeof(UnityEngine.Object), "DoesObjectWithInstanceIDExist", missing);
        Bind(typeof(ScriptableObject), "CreateScriptableObject", create);
        Bind(typeof(Shader), "PropertyToID", propertyId);
        Bind(typeof(Light), "get_shadows", unusedCachedShadow);
        Bind(typeof(GraphicsSettings), "get_INTERNAL_currentRenderPipeline", noGraphicsDevice);
        Bind(typeof(UnityEngine.Camera), "get_cameraType", game);
        Bind(typeof(UnityEngine.Camera), "get_projectionMatrix_Injected", projection);
        Bind(typeof(SystemInfo), "GetGraphicsDeviceType", device);
        Bind(typeof(SystemInfo), "SupportsAsyncCompute", asyncCompute);
    }
    public static T Shell<T>() where T:class => (T)FormatterServices.GetUninitializedObject(typeof(T));
    public static T Alive<T>(T value) where T:UnityEngine.Object {
        // Object.bool checks this token. No native engine exists or can dereference it here.
        typeof(UnityEngine.Object).GetField("m_CachedPtr",Private).SetValue(value, new IntPtr(1));
        return value;
    }
    public static RenderPipelineSettings Defaults() => (RenderPipelineSettings)typeof(RenderPipelineSettings)
        .GetMethod("NewDefault", Static).Invoke(null,null);
    public static FrameSettings CameraDefaults() => (FrameSettings)typeof(FrameSettings)
        .GetMethod("NewDefaultCamera", Static).Invoke(null,null);
    public static FrameSettings Aggregate(HDAdditionalCameraData view, FrameSettings defaults, RenderPipelineSettings asset) {
        object[] args = {default(FrameSettings), Shell<UnityEngine.Camera>(), view, defaults, asset};
        var byRef = typeof(FrameSettings).MakeByRefType();
        typeof(FrameSettings).GetMethod("AggregateFrameSettings", Static, null,
            new[]{byRef,typeof(UnityEngine.Camera),typeof(HDAdditionalCameraData),byRef,typeof(RenderPipelineSettings)},null)
            .Invoke(null,args);
        return (FrameSettings)args[0];
    }
    public static VolumeComponent Component(Type type) {
        var component=(VolumeComponent)Activator.CreateInstance(type,true);
        type.GetMethod("OnEnable", Private).Invoke(component,null);
        // No native curve allocation took place. Never enter the engine's curve
        // finalizer (in particular, during shutdown of this standalone Mono process).
        foreach(var p in component.parameters)
            if(p is AnimationCurveParameter curve && curve.value!=null) GC.SuppressFinalize(curve.value);
        return component;
    }
}
