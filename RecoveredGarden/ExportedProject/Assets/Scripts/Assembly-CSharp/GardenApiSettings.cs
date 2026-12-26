using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

public static class GardenApiSettings
{
    [Serializable] private class Saved { public string endpoint, model, protectedKey; }
    private static bool loaded;
    public static string Endpoint { get; private set; } = "";
    public static string Model { get; private set; } = "";
    public static string ApiKey { get; private set; } = "";
    public static bool RememberKey { get; private set; }
    public static string LoadNotice { get; private set; } = "";
    public static string ConfigPath => Path.Combine(Application.persistentDataPath,"ai-connection.json");
    public static bool CanRemember => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;
    public static void EnsureLoaded()
    {
        if(loaded) return;
        loaded=true;
        if (GardenPlayerCheck.Active) return;
        try
        {
            if(!File.Exists(ConfigPath)) return;
            var saved=JsonUtility.FromJson<Saved>(File.ReadAllText(ConfigPath));
            Endpoint=saved.endpoint ?? ""; Model=saved.model ?? "";
            if(!string.IsNullOrEmpty(saved.protectedKey))
            {
                ApiKey=Unprotect(saved.protectedKey); RememberKey=true;
            }
        }
        catch { ApiKey=""; RememberKey=false; LoadNotice="本机配置未能读取，请重新填写密钥。"; }
    }
    public static void SeedDefaults(string endpoint,string model)
    {
        EnsureLoaded();
        if(string.IsNullOrWhiteSpace(Endpoint)) Endpoint=endpoint ?? "";
        if(string.IsNullOrWhiteSpace(Model)) Model=model ?? "";
    }
    public static bool Validate(string endpoint,string model,string key,out string normalized,out string error)
    {
        normalized=""; error="";
        if(!Uri.TryCreate((endpoint ?? "").Trim(),UriKind.Absolute,out var uri) ||
           (uri.Scheme!="https" && !(uri.Scheme=="http" && uri.IsLoopback)) || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment))
        { error="请填 HTTPS 或本机地址"; return false; }
        if(string.IsNullOrWhiteSpace(model)) { error="请填写服务商提供的模型名。"; return false; }
        if(string.IsNullOrWhiteSpace(key) || key.Contains("\r") || key.Contains("\n")) { error="密钥不能为空或含换行"; return false; }
        var builder=new UriBuilder(uri);
        var path=builder.Path.TrimEnd('/');
        if(path=="") builder.Path="/v1/chat/completions";
        else if(path.EndsWith("/v1",StringComparison.OrdinalIgnoreCase)) builder.Path=path+"/chat/completions";
        normalized=builder.Uri.AbsoluteUri;
        return true;
    }
    public static bool Save(string endpoint,string model,string key,bool remember,out string error)
    {
        if(!Validate(endpoint,model,key,out var normalized,out error)) return false;
        try
        {
            var saved=new Saved {endpoint=normalized,model=model.Trim(),protectedKey=remember?Protect(key.Trim()):""};
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
            File.WriteAllText(ConfigPath,JsonUtility.ToJson(saved,true),new UTF8Encoding(false));
            Endpoint=normalized; Model=model.Trim(); ApiKey=key.Trim(); RememberKey=remember; loaded=true; LoadNotice="";
            return true;
        }
        catch { error="保存失败，请取消本机记住后重试"; return false; }
    }
    public static void ClearKey()
    {
        EnsureLoaded(); ApiKey=""; RememberKey=false;
        try { File.WriteAllText(ConfigPath,JsonUtility.ToJson(new Saved{endpoint=Endpoint,model=Model,protectedKey=""},true)); }
        catch { if(File.Exists(ConfigPath)) throw new IOException("本机密钥文件无法清除，请检查目录权限。"); }
    }
    [StructLayout(LayoutKind.Sequential)] private struct Blob { public int size; public IntPtr data; }
    [DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern bool CryptProtectData(ref Blob data,string description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
    [DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern bool CryptUnprotectData(ref Blob data,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr ptr);
    private static byte[] ConvertKey(byte[] bytes,bool protect)
    {
        if(!CanRemember) throw new PlatformNotSupportedException();
        var input=new Blob{size=bytes.Length,data=Marshal.AllocHGlobal(bytes.Length)};
        var output=new Blob();
        try
        {
            Marshal.Copy(bytes,0,input.data,bytes.Length);
            bool ok=protect?CryptProtectData(ref input,"Garden local connection",IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output):CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);
            if(!ok) throw new InvalidOperationException("Local credential protection failed");
            var result=new byte[output.size]; Marshal.Copy(output.data,result,0,result.Length); return result;
        }
        finally { Marshal.FreeHGlobal(input.data); if(output.data!=IntPtr.Zero) LocalFree(output.data); Array.Clear(bytes,0,bytes.Length); }
    }
    public static string Protect(string key) => Convert.ToBase64String(ConvertKey(Encoding.UTF8.GetBytes(key),true));
    public static string Unprotect(string value) => Encoding.UTF8.GetString(ConvertKey(Convert.FromBase64String(value),false));
}
