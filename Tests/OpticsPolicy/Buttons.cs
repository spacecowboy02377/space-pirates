// A named click is accepted only when the real HUD emits that caption and a button under it.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solar {
    static class Screen {public const int width=1600,height=900;}
    sealed class Texture2D {public static Texture2D whiteTexture => null;}
    sealed class Font : UnityEngine.Object {public static Font CreateDynamicFontFromOSFont(string[] names,int size) => null;}
    sealed class GUIContent {public static GUIContent none => null;}
    sealed class RectOffset {}
    sealed class GUIStyleState {public Color textColor;}
    sealed class GUIStyle {
        public GUIStyle(GUIStyle source) {}
        public static GUIStyle none => null;
        public GUIStyleState normal=new(),focused=new();
        public Font font; public int fontSize; public TextAnchor alignment;
        public bool wordWrap,richText; public RectOffset padding; public TextClipping clipping;
    }
    sealed class Event {
        public static readonly Event current=new();
        public EventType type => EventType.MouseUp;
        public Vector2 mousePosition => new(-1,-1);
    }
    static class GUI {
        public static (GUIStyle label,GUIStyle unused) skin => default;
        public static Matrix4x4 matrix;
        public static Color color;
        static string text,target;
        static Rect label;
        static int hits;
        static readonly List<string> buttons=new();
        public static void Paint(Flight f,string caption=null) {
            buttons.Clear();target=caption;hits=0;
            typeof(Flight).GetMethod("OnGUI",Managed.Private).Invoke(f,null);
            if(caption!=null && hits!=1)throw new Exception("button did not activate exactly once: "+caption);
        }
        public static void Require(string caption) {
            if(!buttons.Contains(caption)) throw new Exception("missing HUD caption: "+caption);
        }
        public static void Label(Rect r,string value,GUIStyle style) {label=r;text=value;}
        public static bool Button(Rect r,GUIContent content,GUIStyle style) {
            if(!r.Contains(label.center)) throw new Exception("button not under its label");
            buttons.Add(text);
            if(target!=text)return false;
            hits++;return true;
        }
        public static void DrawTexture(Rect r, Texture2D texture, ScaleMode mode=default) {}
        public static string PasswordField(Rect r,string value,char mask,int limit,GUIStyle style) => value;
        public static string TextField(Rect r,string value,int limit,GUIStyle style) => value;
        public static Vector2 BeginScrollView(Rect r,Vector2 scroll,Rect area) => throw new NotSupportedException();
        public static void EndScrollView() => throw new NotSupportedException();
    }
}
