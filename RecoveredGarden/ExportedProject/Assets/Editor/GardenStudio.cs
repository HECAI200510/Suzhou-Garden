using System;
using System.IO;
using System.Linq;
using Unity.CodeEditor;
using UnityEngine;
using UnityEditor;

// Use the installed desktop IDE for this solution. Leave an existing choice intact.
public static class GardenStudio
{
    public static void GenerateSolution() => Configure(false);

    private static void Configure(bool setDefaultIfEmpty)
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only");
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Microsoft Visual Studio","2022","Community","Common7","IDE","devenv.exe");
        if (!File.Exists(path)) throw new FileNotFoundException("Visual Studio 2022 was not located.");
        string original=CodeEditor.CurrentEditorInstallation;
        bool empty=string.IsNullOrWhiteSpace(original) && string.IsNullOrWhiteSpace(EditorPrefs.GetString("kScriptsDefaultApp",""));
        bool remember=false;
        try
        {
            CodeEditor.SetExternalScriptEditor(path);
            var editor=CodeEditor.CurrentEditor;
            if(editor==null || !string.Equals(CodeEditor.CurrentEditorInstallation,path,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unity did not register the IDE.");
            editor.SyncAll();
            string dir=Directory.GetParent(Application.dataPath).FullName;
            var files=Directory.GetFiles(dir,"*.sln");
            if(files.Length<1 || !File.Exists(Path.Combine(dir,"Assembly-CSharp.csproj")))
                throw new FileNotFoundException("No solution produced.");
            if (!editor.GetType().FullName.Contains("VisualStudioEditor"))
                throw new InvalidOperationException("Visual Studio adapter has not loaded.");
            remember=setDefaultIfEmpty && empty;
            Debug.Log("GARDEN_VS_SELECTION "+(remember?"set_empty_default":
                string.Equals(original,path,StringComparison.OrdinalIgnoreCase)?"already_selected":empty?"unspecified":"preserved_existing"));
            Debug.Log("GARDEN_VS_OK 2022 "+editor.GetType().FullName+" project="+Path.GetFileName(files[0]));
        }
        finally
        {
            if (!remember) CodeEditor.SetExternalScriptEditor(original ?? "");
        }
    }
    public static void PrepareAndAudit()
    {
        Configure(true);
        RecoveredGardenAudit.Run();
        GardenExhibitPreview.Begin();
    }

    public static void CheckTerrain()
    {
        GenerateSolution();
        Debug.Log("GARDEN_VS_DEFAULT "+CodeEditor.CurrentEditor.GetType().FullName+" "+
            (CodeEditor.CurrentEditorInstallation ?? "").EndsWith("devenv.exe",StringComparison.OrdinalIgnoreCase));
        GardenTerrainPreview.Begin();
    }

    public static void GenerateAndPreview()
    {
        GenerateSolution();
        GardenExhibitPreview.Begin();
    }
}
