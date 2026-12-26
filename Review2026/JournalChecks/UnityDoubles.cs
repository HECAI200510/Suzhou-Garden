// Console test implementation only. Never bind to a Unity profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace UnityEngine
{
    public static class Application
    {
        public static string persistentDataPath { get; private set; }
        public static void NewCase()
        {
            persistentDataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "case-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(persistentDataPath);
        }
    }
    public static class JsonUtility
    {
        public static string ToJson(object value) => new JavaScriptSerializer().Serialize(value);
        public static T FromJson<T>(string text) => new JavaScriptSerializer().Deserialize<T>(text);
    }
    public class Object
    {
        public static readonly List<Object> Scene = new List<Object>();
        public string name;
        private bool destroyed;
        public static implicit operator bool(Object obj) => obj != null && !obj.destroyed;
        public static T[] FindObjectsOfType<T>(bool all) => Scene.OfType<T>().ToArray();
        public static T FindObjectOfType<T>(bool all) => Scene.OfType<T>().FirstOrDefault();
        public static void Destroy(Object obj)
        {
            if (obj is GameObject go && go.owner) go.owner.destroyed = true;
            if (obj) obj.destroyed = true;
        }
    }
    public class ScriptableObject : Object { }
    public class GameObject : Object
    {
        public Object owner;
        public T AddComponent<T>() where T : new() => new T();
        public void SetActive(bool value) { }
    }
    public class MonoBehaviour : Object
    {
        public readonly GameObject gameObject;
        public Transform transform = new Transform();
        public MonoBehaviour() { gameObject = new GameObject { owner = this }; }
        public T GetComponent<T>() where T : new() => new T();
        public void StartCoroutine(System.Collections.IEnumerator routine) { }
    }
    public class CharacterController : Object { public bool isGrounded = true; }
    public class Collider : Object { }
    public class Transform { public Vector3 position, eulerAngles; }
    public struct Vector3
    {
        public float x,y,z;
        [ScriptIgnore] public float sqrMagnitude => x*x + y*y + z*z;
    }
    public struct Quaternion { public static Quaternion Euler(float x,float y,float z) => default; }
    public static class Mathf
    {
        public static float Clamp(float n,float min,float max) => Math.Max(min,Math.Min(max,n));
        public static float Abs(float value) => Math.Abs(value);
        public static int Max(int x,int y) => Math.Max(x,y);
        public static int RoundToInt(float n) => (int)Math.Round(n);
    }
    public class DisallowMultipleComponent : Attribute { }
    public class Header : Attribute { public Header(string title) { } }
    public class HideInInspector : Attribute { }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethod : Attribute
    {
        public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType when) { }
    }
    public enum KeyCode { F5 }
    public static class Input { public static bool GetKeyDown(KeyCode key) => false; }
    public static class Debug { public static void LogWarning(string message) { } }

    // Only the binary record is exercised. There is no graphics device or JPEG codec.
    public enum TextureFormat { RGB24 }
    public enum TextureWrapMode { Clamp }
    public enum RenderTextureFormat { ARGB32 }
    public struct Rect { public Rect(int x,int y,int w,int h) { } }
    public class Texture2D : Object
    {
        public TextureWrapMode wrapMode;
        public int width, height;
        public Texture2D(int w,int h,TextureFormat f,bool m) { width = w; height = h; }
        public void ReadPixels(Rect rect,int x,int y,bool update) { }
        public static bool FailThumbnail;
        public byte[] EncodeToJPG(int quality) => quality == 87 && FailThumbnail
            ? Array.Empty<byte>() : new byte[] { 255,216,(byte)quality,255,217 };
        public bool LoadImage(byte[] bytes,bool unreadable) => throw new NotSupportedException();
    }
    public static class Graphics { public static void Blit(Texture2D src,RenderTexture dest) { } }
    public class RenderTexture
    {
        public static RenderTexture active;
        public static RenderTexture GetTemporary(int w,int h,int depth,RenderTextureFormat f) => new RenderTexture();
        public static void ReleaseTemporary(RenderTexture rt) { }
    }
}
