using System;
using System.Collections.Generic;
using UnityEngine;

public static class GardenChatProtocol
{
    [Serializable] private class Request { public string model; public List<Maomao.Message> messages; public float temperature=0.7f; public int max_tokens=200; }
    [Serializable] private class Reply { public Choice[] choices = null; }
    [Serializable] private class Choice { public Maomao.Message message = null; }
    public static string MakeRequest(string model,List<Maomao.Message> messages) => JsonUtility.ToJson(new Request{model=model,messages=messages});
    public static bool TryReadReply(string json,out string content)
    {
        content="";
        try
        {
            var reply=JsonUtility.FromJson<Reply>(json);
            if(reply?.choices==null || reply.choices.Length==0 || string.IsNullOrWhiteSpace(reply.choices[0]?.message?.content)) return false;
            content=reply.choices[0].message.content; return true;
        }
        catch { return false; }
    }
    public static string ErrorMessage(long status)
    {
        if(status==401 || status==403) return "请核对密钥和访问权限";
        if(status==404) return "找不到服务，检查地址和模型名";
        if(status==429) return "稍后再试，或查看可用额度";
        if(status>=500) return "问答服务暂不可用";
        if(status==0) return "未能连接，请检查网络";
        return "问答请求失败，请查看设置";
    }
}
