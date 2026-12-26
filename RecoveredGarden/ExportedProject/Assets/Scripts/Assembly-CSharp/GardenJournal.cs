using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// Only scene progress lives here. Do not serialize component graphs, chat history,
// service configuration or PlayerPrefs. A previous complete visit is retained.
[DisallowMultipleComponent]
public sealed class GardenJournal : MonoBehaviour
{
    [Serializable] private sealed class Visit
    {
        public Vector3 position;
        public float facing, yaw, pitch, zoom;
        public TimeManager.TimeState era;
        public string[] carried, used, cleared;
        public bool doorOpen, wallRestored;
        public Dial[] dials;
    }

    [Serializable] private sealed class Dial
    {
        public string id;
        public float[] angles;
    }

    private sealed class Progress
    {
        public Visit visit;
        public byte[] wiped;
        public readonly List<PhotoData> photos = new List<PhotoData>();
    }

    public static GardenJournal Instance { get; private set; }
    private const int Magic = 0x4752444E, Version = 1, HashSize = 32;
    private readonly Dictionary<string,ItemData> items = new Dictionary<string,ItemData>();
    private readonly Dictionary<string,RubbleInteraction> obstacles = new Dictionary<string,RubbleInteraction>();
    private RotatePuzzleInteraction[] puzzles;
    private PlayAnimationInteract door;
    private AlembicPhotoEventListener wall;
    private bool usedBackup;
    private static string directory;
    private static string Folder
    {
        get
        {
            if (!string.IsNullOrEmpty(directory)) return directory;
            #if UNITY_EDITOR
            // Batch previews reload the scene repeatedly and must never share player saves.
            if (Application.isBatchMode)
                return directory = Path.Combine(Path.GetTempPath(),"GardenVisitPreview-" + Guid.NewGuid().ToString("N"));
            #endif
            return directory = Path.Combine(Application.persistentDataPath,"GardenVisit");
        }
    }
    private static string FileName => Path.Combine(Folder,"visit-v1.garden");
    public static bool HasSave => File.Exists(FileName) || File.Exists(FileName+".bak");
    #if UNITY_EDITOR
    public static string PreviewFile => Application.isBatchMode ? FileName : null;
    #endif

    private void Awake()
    {
        Instance = this;
        foreach (var obj in FindObjectsOfType<ItemPickup>(true)) Register(obj.itemToAdd);
        foreach (var obj in FindObjectsOfType<FragmentCombineInteract>(true))
            foreach (var part in obj.requiredFragments) Register(part);
        foreach (var obj in FindObjectsOfType<PlaqueWipeInteraction>(true)) Register(obj.itemToAdd);
        foreach (var obj in FindObjectsOfType<RubbleInteraction>(true))
        {
            if (!obj.requiredTool) continue;
            Register(obj.requiredTool);
            // The two vines share shears but occupy independent places.
            obstacles.Add(obj.name,obj);
        }
        puzzles = FindObjectsOfType<RotatePuzzleInteraction>(true);
        foreach (var p in puzzles) Register(p.rewardItem);
        door = FindObjectOfType<PlayAnimationInteract>(true);
        wall = FindObjectOfType<AlembicPhotoEventListener>(true);
        if (!GetComponent<GardenPause>()) gameObject.AddComponent<GardenPause>();
    }

    private void Register(ItemData item)
    {
        if (!item || string.IsNullOrEmpty(item.id)) return;
        if (items.TryGetValue(item.id,out var original) && item != original)
            throw new InvalidOperationException("Duplicate garden item id: " + item.id);
        items[item.id] = item;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        if (Input.GetKeyDown(KeyCode.F5) && GardenUiInput.Exploring && !GardenUiInput.BlockWorldInput)
            StartCoroutine(SaveAfterInteraction());
    }

    private System.Collections.IEnumerator SaveAfterInteraction()
    {
        // Destruction of a cleared vine is deferred by Unity until the end of the frame.
        yield return null;
        Save();
    }

    public bool Save()
    {
        bool paused = GardenUiInput.OwnedBy(GetComponent<GardenPause>());
        var player = Move3D.Active;
        if ((!paused && !GardenUiInput.CanExplore) || !player || !player.controller ||
            !player.controller.isGrounded || player.InAir || player.WaterDepth > Move3D.DeepWater ||
            AlembicPhotoEventListener.IsRepairing || PlaqueWipeInteraction.IsFinishing ||
            !TimeManager.Instance || TimeManager.Instance.IsSwitching)
        {
            if (UIManager.Instance) UIManager.Instance.Notify("请在修缮结束后站稳保存");
            return false;
        }
        string temp = FileName+".tmp";
        try
        {
            var cam = UniversalCamera.Instance;
            var bag = InventoryManager.Instance;
            var visit = new Visit
            {
                position = player.transform.position,
                facing = player.transform.eulerAngles.y,
                yaw = cam.currentX, pitch = cam.currentY, zoom = cam.currentDistance,
                era = TimeManager.Instance.CurrentState,
                carried = bag.inventory.Select(i=>i.id).ToArray(),
                used = bag.Used.Select(i=>i.id).ToArray(),
                cleared = obstacles.Where(o=>!o.Value).Select(o=>o.Key).ToArray(),
                wallRestored = !wall,
                doorOpen = door && door.Triggered,
                dials = puzzles.Select(p=>new Dial { id=p.rewardItem.id, angles=p.Angles() }).ToArray()
            };
            Validate(visit);
            Directory.CreateDirectory(Folder);
            using (var file = new FileStream(temp,FileMode.Create,FileAccess.ReadWrite,FileShare.None))
            using (var writer = new BinaryWriter(file,Encoding.UTF8,true))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(JsonUtility.ToJson(visit));
                var wipe = WipeMiniGameUI.Instance;
                var bits = wipe ? wipe.SavedMask() : Array.Empty<byte>();
                writer.Write(bits.Length);
                writer.Write(bits);
                var album = AlbumManager.Instance.savedPhotos;
                writer.Write(album.Count);
                foreach (var photo in album) photo.Write(writer);
                writer.Flush();
                file.Position = 0;
                using (var hash = SHA256.Create()) writer.Write(hash.ComputeHash(file));
                writer.Flush();
                file.Flush(true);
            }

            // A new visit never calls TryResume. Damage can also occur after a successful load.
            if (File.Exists(FileName))
            {
                string backup = FileName+".bak";
                if (usedBackup || (File.Exists(backup) && !CanRotatePrimary())) backup = null;
                File.Replace(temp,FileName,backup);
            }
            else File.Move(temp,FileName);
            usedBackup = false;
            if (UIManager.Instance) UIManager.Instance.Notify("进度已保存");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Garden save could not be completed: " + e.GetType().Name);
            if (UIManager.Instance) UIManager.Instance.Notify(e is InvalidDataException ?
                "进度数据异常，未保存" : "保存失败，请检查磁盘");
            return false;
        }
    }

    private void Validate(Visit v)
    {
        if (v == null || !(v.position.sqrMagnitude < 1000*1000) || v.position.y < -6 ||
            !(Mathf.Abs(v.facing) < 361) || !(Mathf.Abs(v.yaw) < 1e9f) || !(Mathf.Abs(v.pitch) < 90) ||
            !(v.zoom > 0 && v.zoom < 150) || (v.era != TimeManager.TimeState.Decay &&
            v.era != TimeManager.TimeState.Prosperity) || v.carried == null || v.used == null ||
            v.cleared == null || v.dials == null || v.dials.Length != puzzles.Length || v.dials.Any(d=>d==null))
            throw new InvalidDataException();
        var all = new HashSet<string>();
        foreach (var id in v.carried.Concat(v.used))
            if (!items.ContainsKey(id) || !all.Add(id)) throw new InvalidDataException();
        foreach (var name in v.cleared)
            if (!obstacles.ContainsKey(name)) throw new InvalidDataException();
        foreach (var puzzle in puzzles)
        {
            var entry = v.dials.Single(d=>d.id==puzzle.rewardItem.id);
            if (entry.angles == null || entry.angles.Length != puzzle.puzzleTargets.Length ||
                entry.angles.Any(a=>!(Mathf.Abs(a)<361))) throw new InvalidDataException();
        }
    }

    // Only an invalid visit may be replaced without rotating the previous backup.
    // Other I/O failures propagate to Save so a temporary access problem cannot cost a slot.
    private bool CanRotatePrimary()
    {
        try
        {
            Read(FileName,verifyOnly:true);
            return true;
        }
        catch (Exception e) when (e is InvalidDataException || e is EndOfStreamException ||
            e is ArgumentException || e is FormatException || e is InvalidOperationException)
        {
            Debug.LogWarning("Garden visit invalid, keeping previous backup: " + e.GetType().Name);
            return false;
        }
    }

    private Progress Read(string path,bool verifyOnly = false)
    {
        using (var file = File.OpenRead(path))
        using (var reader = new BinaryReader(file,Encoding.UTF8,true))
        {
            // Verify the entire file before deserializing or making any change to the scene.
            const int chunk = 64 * 1024;
            long remaining = file.Length - HashSize;
            if (remaining < 16) throw new InvalidDataException();
            var buffer = new byte[chunk];
            using (var hash = SHA256.Create())
            {
                while (remaining > 0)
                {
                    int n = file.Read(buffer,0,(int)Math.Min(remaining,chunk));
                    if (n == 0) throw new EndOfStreamException();
                    hash.TransformBlock(buffer,0,n,buffer,0);
                    remaining -= n;
                }
                hash.TransformFinalBlock(Array.Empty<byte>(),0,0);
                if (!hash.Hash.SequenceEqual(reader.ReadBytes(HashSize))) throw new InvalidDataException();
            }
            file.Position = 0;
            if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version) throw new InvalidDataException();
            var result = new Progress { visit = JsonUtility.FromJson<Visit>(reader.ReadString()) };
            Validate(result.visit);
            int nBits = reader.ReadInt32();
            if (nBits != 0 && (!WipeMiniGameUI.Instance || nBits != WipeMiniGameUI.Instance.MaskLength))
                throw new InvalidDataException();
            if (verifyOnly) file.Position += nBits;
            else result.wiped = reader.ReadBytes(nBits);
            int nPhotos = reader.ReadInt32();
            if (nPhotos < 0 || nPhotos > (file.Length-HashSize-file.Position)/20) throw new InvalidDataException();
            for (int i=0;i<nPhotos;i++)
            {
                if (verifyOnly) PhotoData.Verify(reader);
                else result.photos.Add(new PhotoData(reader));
            }
            if (file.Position != file.Length - HashSize) throw new InvalidDataException();
            return result;
        }
    }

    public bool TryResume(out bool backup)
    {
        backup = false;
        if (GardenUiInput.Playing || !Move3D.Active || !TimeManager.Instance || !InventoryManager.Instance ||
            !AlbumManager.Instance || !UniversalCamera.Instance) return false;
        Progress data = null;
        foreach (var path in new[]{FileName,FileName+".bak"})
        {
            if (!File.Exists(path)) continue;
            try
            {
                data = Read(path);
                backup = path != FileName;
                break;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Garden visit unavailable: " + e.GetType().Name);
            }
        }
        if (data == null) return false;
        usedBackup = backup;
        Restore(data);
        return true;
    }

    private void Restore(Progress data)
    {
        var v = data.visit;
        var bag = InventoryManager.Instance;
        bag.Restore(v.carried.Select(id=>items[id]),v.used.Select(id=>items[id]));
        foreach (var pickup in FindObjectsOfType<ItemPickup>(true))
            if (bag.HasItem(pickup.itemToAdd) || bag.WasUsed(pickup.itemToAdd)) Destroy(pickup.gameObject);
        foreach (var repair in FindObjectsOfType<FragmentCombineInteract>(true))
        {
            if (repair.requiredFragments.Count == 0 || !repair.requiredFragments.All(bag.WasUsed)) continue;
            repair.RevealModel();
            Destroy(repair.gameObject);
        }
        foreach (var obstacle in v.cleared)
        {
            var o = obstacles[obstacle];
            if (!o) continue;
            if (o.gateToOpen) o.gateToOpen.SetActive(false);
            Destroy(o.gameObject);
        }
        if (v.wallRestored && wall)
        {
            if (wall.obj) wall.obj.SetActive(true);
            foreach (var vine in FindObjectsOfType<PhotoDestroyEventListener>(true))
                if (vine.requiredTargetID == wall.requiredTargetID) Destroy(vine.gameObject);
            Destroy(wall.gameObject);
        }
        foreach (var p in puzzles)
            p.RestoreAngles(v.dials.Single(entry=>entry.id==p.rewardItem.id).angles,bag.WasUsed(p.rewardItem));
        foreach (var plaque in FindObjectsOfType<PlaqueWipeInteraction>(true))
        {
            if (!bag.WasUsed(plaque.itemToAdd)) continue;
            plaque.newObj();
            Destroy(plaque.gameObject);
        }
        if (WipeMiniGameUI.Instance) WipeMiniGameUI.Instance.RestoreMask(data.wiped);
        if (v.doorOpen && door) door.RestoreOpen();
        foreach (var photo in data.photos) AlbumManager.Instance.SavePhoto(photo);
        foreach (var lake in FindObjectsOfType<LakeWaterController>(true)) lake.SyncToRepairs();

        TimeManager.Instance.ApplyState(v.era);
        var player = Move3D.Active;
        player.WarpToSurface(v.position,Quaternion.Euler(0,v.facing,0));
        var cam = UniversalCamera.Instance;
        cam.currentX = v.yaw;
        cam.currentY = v.pitch;
        cam.currentDistance = Mathf.Clamp(v.zoom,cam.minDistance,cam.maxDistance);
        cam.EnterGarden();
        Agent.Rejoin(player);
    }
}
