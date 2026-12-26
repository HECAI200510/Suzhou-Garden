using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class GardenMenuTypography
{
    [Serializable] public class Entry {public string prefab,text,font;public bool white,blackOutline;}
    [Serializable] public class Report {public Entry[] labels;}
    public static void Apply()
    {
        var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/ArtPass/UI/Fonts/STHUPO.ttf");
        if(!font)throw new Exception("华文琥珀字体未导入");
        var rows=new List<Entry>();
        foreach(string name in new[]{"SettingPanel","ExtraPanel"})
        {
            string path="Assets/Resources/ui/"+name+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach(var label in root.GetComponentsInChildren<Text>(true))
                {
                    if(label.text=="Quit")label.text="返回";
                    if(label.text=="Music")label.text="音乐";
                    if(label.text=="Sound")label.text="音效";
                    label.font=font;label.fontStyle=FontStyle.Normal;label.color=Color.white;label.material=null;label.raycastTarget=false;
                    var outline=label.GetComponent<Outline>();if(!outline)outline=label.gameObject.AddComponent<Outline>();
                    outline.effectColor=Color.black;outline.effectDistance=new Vector2(2.4f,-2.4f);outline.useGraphicAlpha=true;
                    rows.Add(new Entry{prefab=name,text=label.text,font=font.name,white=label.color==Color.white,blackOutline=outline.effectColor==Color.black});
                }
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();File.WriteAllText(GardenTerrainSurvey.Output("menu-typography.json"),JsonUtility.ToJson(new Report{labels=rows.ToArray()},true));
    }
}
