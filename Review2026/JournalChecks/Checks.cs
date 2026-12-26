using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using SceneObject = UnityEngine.Object;
using Era = TimeManager.TimeState;

[assembly: AssemblyTitle("GardenJournal offline regression checks")]
[assembly: AssemblyVersion("2026.12.27.1")]

internal static class Checks
{
    private static string Primary => Path.Combine(Application.persistentDataPath,"GardenVisit","visit-v1.garden");
    private static string Backup => Primary + ".bak";
    private static readonly string[] Subjects = {"zhaobi_full","louchuang","duijing_ting","kuangjing","loujing","jiejing"};
    private static readonly string[] Barriers = {"障碍","tengwan(easy).3 (3)","tengwan(easy).3 (2)"};
    private static int passed, failed;

    private static void Require(bool ok, string what)
    {
        if (!ok) throw new Exception(what);
    }

    private static void Test(string name, Action run)
    {
        try
        {
            Application.NewCase();
            // GardenJournal keeps a process-wide directory across scene reloads.
            typeof(GardenJournal).GetField("directory",BindingFlags.NonPublic | BindingFlags.Static).SetValue(null,null);
            run();
            Console.WriteLine("PASS " + name);
            passed++;
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL " + name + " - " + ex);
            failed++;
        }
    }

    private static void Awake(object obj) =>
        obj.GetType().GetMethod("Awake",BindingFlags.NonPublic | BindingFlags.Instance).Invoke(obj,null);

    private static GardenJournal Start()
    {
        SceneObject.Scene.Clear();
        GardenUiInput.Playing = true;
        Move3D.Active = new Move3D { controller = new CharacterController() };
        UniversalCamera.Instance = new UniversalCamera();
        TimeManager.Instance = new TimeManager();
        AlbumManager.Instance = new AlbumManager();
        WipeMiniGameUI.Instance = new WipeMiniGameUI();
        Awake(new InventoryManager());
        var shears = new ItemData { id = "tool_clean1" };
        foreach (var name in Barriers)
            SceneObject.Scene.Add(new RubbleInteraction {name = name,
                requiredTool = name == Barriers[0] ? new ItemData { id = "tool_clean" } : shears});
        foreach (var id in new[]{"zhu","disk"})
            SceneObject.Scene.Add(new RotatePuzzleInteraction { rewardItem = new ItemData { id = id } });
        var journal = new GardenJournal();
        Awake(journal);
        return journal;
    }

    // An independent v1 fixture, including a different puzzle order and two distinct vine names.
    private static byte[] Visit(Era era, string subject = "zhaobi_full", bool badImage = false, int padding = 0)
    {
        using (var stream = new MemoryStream())
        using (var w = new BinaryWriter(stream,Encoding.UTF8,true))
        {
            w.Write(0x4752444E);
            w.Write(1);
            w.Write(@"{""position"":{""x"":3,""y"":2,""z"":-30},""facing"":10,""yaw"":25,""pitch"":15,""zoom"":6,""era"":" + (int)era +
                @",""carried"":[""tool_clean1""],""used"":[""tool_clean"",""disk""],""cleared"":[""障碍"",""tengwan(easy).3 (3)""],
                ""doorOpen"":false,""wallRestored"":true,""dials"":[{""id"":""disk"",""angles"":[0,0,0,0]},{""id"":""zhu"",""angles"":[5,25,35,45]}]}");
            w.Write(2);
            w.Write(new byte[]{1,64});
            w.Write(Subjects.Length);
            foreach (var id in Subjects)
            {
                w.Write(id == Subjects[0] ? subject : id);
                w.Write("游园" + id);
                w.Write(1.5f);
                w.Write(5+padding);
                w.Write(new byte[]{255,216,92});
                if (padding > 0) w.Write(new byte[padding]);
                w.Write(new byte[]{255,217});
                w.Write(5);
                w.Write(new byte[]{255,216,87,255,(byte)(badImage ? 0 : 217)});
            }
            w.Flush();
            using (var sha = SHA256.Create()) w.Write(sha.ComputeHash(stream.ToArray()));
            return stream.ToArray();
        }
    }

    private static void Seed(byte[] main, byte[] backup = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Primary));
        if (main != null) File.WriteAllBytes(Primary,main);
        if (backup != null) File.WriteAllBytes(Backup,backup);
    }

    private static GardenJournal Resume(Era era, bool expectBackup)
    {
        var journal = Start();
        GardenUiInput.Playing = false;
        Require(journal.TryResume(out var fallback) && fallback == expectBackup, "wrong slot or no visit");
        Require(TimeManager.Instance.CurrentState == era && Move3D.Active.transform.position.z == -30, "era or position");
        Require(UniversalCamera.Instance.currentX == 25 && UniversalCamera.Instance.currentDistance == 6, "camera");
        Require(WipeMiniGameUI.Instance.mask.SequenceEqual(new byte[]{1,64}), "wipe mask");
        Require(InventoryManager.Instance.HasItemById("tool_clean1"), "shears");
        var puzzles = SceneObject.Scene.OfType<RotatePuzzleInteraction>();
        Require(puzzles.Single(p => p.rewardItem.id == "disk").solved &&
            puzzles.Single(p => p.rewardItem.id == "zhu").angles[1] == 25, "reward ID or angles");
        Require(SceneObject.Scene.OfType<RubbleInteraction>().Single(o => o).name == Barriers[2], "barriers");
        Require(AlbumManager.Instance.savedPhotos.Select(p => p.photoID).SequenceEqual(Subjects), "six photos");
        GardenUiInput.Playing = true;
        return journal;
    }

    private static void Protect(byte[] invalid)
    {
        var good = Visit(Era.Prosperity);
        Seed(invalid,good);
        Require(Start().Save(),"new game could not save");
        Require(File.ReadAllBytes(Backup).SequenceEqual(good),"valid backup overwritten");
        File.WriteAllBytes(Primary,new byte[]{0});
        Resume(Era.Prosperity,true);
    }

    public static int Main()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        foreach (Era era in new[]{Era.Decay,Era.Prosperity})
        {
            Test("v1 " + era + " restore, save and reload", () => {
                var old = Visit(era);
                Seed(old);
                Require(Resume(era,false).Save(),"resave");
                Require(File.ReadAllBytes(Backup).SequenceEqual(old),"rotation");
                Resume(era,false);
            });
        }
        Test("fresh save, then rotate valid primary over old backup", () => {
            var journal = Start();
            Require(!GardenJournal.HasSave && journal.Save() && !File.Exists(Backup),"first save");
            var first = File.ReadAllBytes(Primary);
            File.WriteAllBytes(Backup,Visit(Era.Prosperity));
            TimeManager.Instance.CurrentState = Era.Prosperity;
            Require(journal.Save() && File.ReadAllBytes(Backup).SequenceEqual(first),"rotate valid file");
        });
        Test("missing primary: backup only", () => {
            var good = Visit(Era.Decay);
            Seed(null,good);
            Require(Resume(Era.Decay,true).Save() && File.ReadAllBytes(Backup).SequenceEqual(good),"backup changed");
        });
        Test("continue after damage and resave", () => {
            var good = Visit(Era.Decay);
            Seed(new byte[]{0},good);
            Require(Resume(Era.Decay,true).Save() && File.ReadAllBytes(Backup).SequenceEqual(good),"backup changed");
            Resume(Era.Decay,false);
        });
        Test("large album and second rotation after recovery", () => {
            var good = Visit(Era.Prosperity,padding:65537);
            Seed(new byte[]{0},good);
            var journal = Resume(Era.Prosperity,true);
            Require(journal.Save() && File.ReadAllBytes(Backup).SequenceEqual(good),"lost original backup");
            var first = File.ReadAllBytes(Primary);
            Require(first.Length > 6*65536,"album truncated");
            TimeManager.Instance.CurrentState = Era.Decay;
            Require(journal.Save() && File.ReadAllBytes(Backup).SequenceEqual(first),"rotation did not resume");
            Resume(Era.Decay,false);
            File.WriteAllBytes(Primary,new byte[]{0});
            Resume(Era.Prosperity,true);
        });
        Test("new game: truncated primary", () => Protect(new byte[]{0}));
        Test("new game: damaged checksum", () => {
            var damaged = Visit(Era.Decay);
            damaged[damaged.Length-1] ^= 1;
            Protect(damaged);
        });
        Test("new game: invalid era with intact checksum", () => Protect(Visit((Era)7)));
        Test("new game: unknown photo with intact checksum", () => Protect(Visit(Era.Decay,"unknown")));
        Test("new game: damaged thumbnail with intact checksum", () => Protect(Visit(Era.Decay,badImage:true)));
        Test("primary damaged after continuing", () => {
            var good = Visit(Era.Prosperity);
            Seed(Visit(Era.Decay),good);
            var journal = Resume(Era.Decay,false);
            File.WriteAllBytes(Primary,new byte[]{0});
            Require(journal.Save() && File.ReadAllBytes(Backup).SequenceEqual(good),"valid backup overwritten");
        });
        Test("both invalid: no partial restore", () => {
            Seed(Visit(Era.Decay,badImage:true),new byte[]{1});
            var journal = Start();
            GardenUiInput.Playing = false;
            Require(!journal.TryResume(out var backup) && !backup && AlbumManager.Instance.savedPhotos.Count == 0 &&
                InventoryManager.Instance.inventory.Count == 0 && Move3D.Active.transform.position.z == 0,"partial restore");
        });
        Test("blocked save leaves both slots intact", () => {
            var a = Visit(Era.Decay); var b = Visit(Era.Prosperity);
            Seed(a,b);
            var journal = Start();
            TimeManager.Instance.IsSwitching = true;
            Require(!journal.Save(),"saved mid-switch");
            TimeManager.Instance.IsSwitching = false;
            using (File.Open(Primary+".tmp",FileMode.CreateNew,FileAccess.Write,FileShare.None))
                Require(!journal.Save(),"temp lock ignored");
            Require(File.ReadAllBytes(Primary).SequenceEqual(a) && File.ReadAllBytes(Backup).SequenceEqual(b),"slot changed");
        });
        Test("exclusive primary lock leaves both slots intact", () => {
            var a = Visit(Era.Decay); var b = Visit(Era.Prosperity);
            Seed(a,b);
            var journal = Start();
            using (File.Open(Primary,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Require(!journal.Save(),"lock ignored");
            Require(File.ReadAllBytes(Primary).SequenceEqual(a) && File.ReadAllBytes(Backup).SequenceEqual(b),"slot changed");
        });
        Test("unreadable outgoing photo cannot be committed", () => {
            var a = Visit(Era.Decay); var b = Visit(Era.Prosperity);
            Seed(a,b);
            var journal = Resume(Era.Decay,false);
            AlbumManager.Instance.savedPhotos[0].photoID = "unknown";
            Require(!journal.Save(),"invalid album reported as saved");
            Require(File.ReadAllBytes(Primary).SequenceEqual(a) && File.ReadAllBytes(Backup).SequenceEqual(b),"slot changed");
        });
        Test("empty encoded thumbnail rejected before album entry", () => {
            Texture2D.FailThumbnail = true;
            try
            {
                new PhotoData(Subjects[0],"test","",new Texture2D(600,400,TextureFormat.RGB24,false));
            }
            catch (InvalidDataException) { return; }
            finally { Texture2D.FailThumbnail = false; }
            throw new Exception("empty thumbnail accepted");
        });
        Test("six valid captures plus repeat survive a round trip", () => {
            var journal = Start();
            var ids = Subjects.Concat(new[]{Subjects[0]}).ToArray();
            foreach (var id in ids)
                AlbumManager.Instance.SavePhoto(new PhotoData(id,"游园"+id,"",
                    new Texture2D(600,400,TextureFormat.RGB24,false)));
            Require(journal.Save(),"valid photos rejected");
            journal = Start();
            GardenUiInput.Playing = false;
            Require(journal.TryResume(out var backup) && !backup,"fresh album missing");
            var photos = AlbumManager.Instance.savedPhotos;
            Require(photos.Select(p => p.photoID).SequenceEqual(ids) &&
                photos.All(p => p.Aspect == 1.5f && p.title == "游园"+p.photoID),"album changed");
        });
        Console.WriteLine("RESULT {0} passed, {1} failed",passed,failed);
        return failed == 0 ? 0 : 1;
    }
}
