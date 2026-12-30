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
        public string json;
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
    private bool usedBackup, primaryKnownGood;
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
        if (write != null) FinishWrite();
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
        SaveAsync();
    }

    // Snapshot Unity state on the game thread. The worker sees only immutable
    // strings, values, copied masks and the existing encoded JPEG buffers.
    private sealed class Checkpoint
    {
        public string path, json;
        public byte[] mask;
        public PhotoData[] photos;
        public bool keepBackup, checkPrimary;
    }

    private System.Threading.Tasks.Task write;
    private Action<bool> onWritten;
    public bool IsSaving => write != null;

    // 在主线程上把背包、相机记录和场景状态取成快照。写盘线程不再访问任何仍可能变化的 Unity 对象。
    private Checkpoint Snapshot()
    {
        bool paused = GardenUiInput.OwnedBy(GetComponent<GardenPause>());
        var player = Move3D.Active;
        if ((!paused && !GardenUiInput.CanExplore) || !player || !player.controller ||
            !player.controller.isGrounded || player.InAir || player.WaterDepth > Move3D.DeepWater ||
            AlembicPhotoEventListener.IsRepairing || PlaqueWipeInteraction.IsFinishing ||
            !TimeManager.Instance || TimeManager.Instance.IsSwitching)
        {
            if (UIManager.Instance) UIManager.Instance.Notify("修缮完成后，站稳再存档");
            return null;
        }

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
        var wipe = WipeMiniGameUI.Instance;
        return new Checkpoint {
            path = FileName, json = JsonUtility.ToJson(visit),
            mask = wipe ? wipe.SavedMask() : Array.Empty<byte>(),
            photos = AlbumManager.Instance.savedPhotos.Select(photo=>photo.Snapshot()).ToArray(),
            keepBackup = usedBackup,
            checkPrimary = !usedBackup && !primaryKnownGood
        };
    }

    // 先写临时文件，再替换主档。若刚从备份恢复，切勿拿损坏的旧主档覆盖仅存的可读备份。
    private static void Commit(Checkpoint data)
    {
        string temp = data.path + ".tmp";
        bool created = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(data.path));
            using (var file = new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None,65536))
            using (var hash = SHA256.Create())
            {
                created = true;
                // Hash the exact v1 byte stream as it is written. No rewind or second disk pass.
                using (var stream = new CryptoStream(file,hash,CryptoStreamMode.Write,true))
                using (var writer = new BinaryWriter(stream,Encoding.UTF8,true))
                {
                    writer.Write(Magic);
                    writer.Write(Version);
                    writer.Write(data.json);
                    writer.Write(data.mask.Length);
                    writer.Write(data.mask);
                    writer.Write(data.photos.Length);
                    foreach (var photo in data.photos) photo.Write(writer);
                    writer.Flush();
                    stream.FlushFinalBlock();
                }
                byte[] digest = hash.Hash;
                file.Write(digest,0,digest.Length);
                file.Flush(true);
            }
            if (File.Exists(data.path))
            {
                // A new visit can skip Continue entirely. Never rotate a damaged
                // primary over an existing backup when its integrity is unknown.
                string backup = data.path+".bak";
                bool keep = data.keepBackup ||
                    (data.checkPrimary && File.Exists(backup) && !IntactHeader(data.path));
                File.Replace(temp,data.path,keep ? null : backup);
            }
            else File.Move(temp,data.path);
            created = false;
        }
        finally
        {
            if (created) try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static bool IntactHeader(string path)
    {
        try
        {
            using (var previous = File.OpenRead(path))
            using (var stream = VerifiedPayload(previous,previous.Length-HashSize,true))
            using (var reader = new BinaryReader(stream,Encoding.UTF8,true))
                return reader.ReadInt32() == Magic && reader.ReadInt32() == Version;
        }
        catch (InvalidDataException) { return false; }
        catch (EndOfStreamException) { return false; }
    }

    private bool Report(Exception failure)
    {
        if (failure == null) { usedBackup = false; primaryKnownGood = true; }
        else Debug.LogWarning("Garden save could not be completed: " + failure.GetType().Name);
        if (UIManager.Instance)
            UIManager.Instance.Notify(failure == null ? "进度已保存" : "未能保存，请检查磁盘");
        return failure == null;
    }

    // Existing synchronous checkpoint API for tools and explicit callers.
    public bool Save()
    {
        if (IsSaving) return false;
        try
        {
            var data = Snapshot();
            if (data == null) return false;
            Commit(data);
        }
        catch (Exception e) { return Report(e); }
        return Report(null);
    }

    public void SaveAsync(Action<bool> completed = null)
    {
        if (IsSaving) { completed?.Invoke(false); return; }
        Checkpoint data;
        try
        {
            data = Snapshot();
            if (data != null)
            {
                write = System.Threading.Tasks.Task.Run(()=>Commit(data));
                onWritten = completed;
                return;
            }
        }
        catch (Exception e) { Report(e); }
        completed?.Invoke(false);
    }

    // Never wait for a Unity continuation from OnApplicationPause or shutdown.
    // Notification and any menu transition are deferred until the next active frame.
    private Exception FinishWrite()
    {
        try { write.GetAwaiter().GetResult(); return null; }
        catch (Exception e) { return e; }
    }

    private void Update()
    {
        if (write == null || !write.IsCompleted) return;
        var failure = FinishWrite();
        var done = onWritten;
        write = null;
        onWritten = null;
        bool success = Report(failure);
        done?.Invoke(success);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && write != null) FinishWrite();
    }

    private void OnApplicationQuit()
    {
        if (write != null) FinishWrite();
    }

    // 先核对物品和机关引用，避免只恢复了半座园子。新增可存物件时，也要在这里考虑旧档中缺失的情况。
    private void Validate(Visit v)
    {
        if (v == null || !(v.position.sqrMagnitude < 1000*1000) || v.position.y < -6 ||
            !(Mathf.Abs(v.facing) < 361) || !(Mathf.Abs(v.yaw) < 1e9f) || !(Mathf.Abs(v.pitch) < 90) ||
            !(v.zoom > 0 && v.zoom < 150) || (v.era != TimeManager.TimeState.Decay &&
            v.era != TimeManager.TimeState.Prosperity) || v.carried == null || v.used == null ||
            v.cleared == null || v.dials == null || v.dials.Length != puzzles.Length)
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

    // Verify before parsing, even when the primary file is corrupt. Small
    // journals fit in one bounded read. Large albums keep the streaming path.
    private static Stream VerifiedPayload(FileStream file, long length, bool streamOnly=false)
    {
        if (length < 16) throw new InvalidDataException();
        using (var hash = SHA256.Create())
        {
            if (!streamOnly && length <= 4 * 1024 * 1024)
            {
                byte[] bytes = new byte[(int)length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int n = file.Read(bytes,offset,bytes.Length-offset);
                    if (n == 0) throw new EndOfStreamException();
                    offset += n;
                }
                var digest = hash.ComputeHash(bytes);
                for (int k=0;k<HashSize;k++)
                    if (file.ReadByte() != digest[k]) throw new InvalidDataException();
                return new MemoryStream(bytes,false);
            }

            var buffer = new byte[64*1024];
            long left = length;
            while (left > 0)
            {
                int n = file.Read(buffer,0,(int)Math.Min(left,buffer.Length));
                if (n == 0) throw new EndOfStreamException();
                hash.TransformBlock(buffer,0,n,buffer,0);
                left -= n;
            }
            hash.TransformFinalBlock(Array.Empty<byte>(),0,0);
            var expected = hash.Hash;
            for (int k=0;k<HashSize;k++)
                if (file.ReadByte() != expected[k]) throw new InvalidDataException();
            file.Position=0;
            return file;
        }
    }

    // All work through this method uses managed data only. Unity state,
    // including the mask dimensions, is sampled before dispatching the task.
    private static Progress Read(string path, int maskLength)
    {
        using (var file = File.OpenRead(path))
        {
            long length = file.Length - HashSize;
            using (var payload = VerifiedPayload(file,length))
            using (var reader = new BinaryReader(payload,Encoding.UTF8,true))
            {
                if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                    throw new InvalidDataException();
                var result = new Progress { json = reader.ReadString() };
                int nBits = reader.ReadInt32();
                if (nBits < 0 || (nBits != 0 && nBits != maskLength)) throw new InvalidDataException();
                result.wiped = reader.ReadBytes(nBits);
                int nPhotos = reader.ReadInt32();
                if (nPhotos < 0 || nPhotos > (length-payload.Position)/20) throw new InvalidDataException();
                for (int i=0;i<nPhotos;i++) result.photos.Add(new PhotoData(reader));
                if (payload.Position != length) throw new InvalidDataException();
                return result;
            }
        }
    }

    public bool IsResuming { get; private set; }

    private static bool CanResume => !GardenUiInput.Playing && Move3D.Active &&
        TimeManager.Instance && InventoryManager.Instance && AlbumManager.Instance && UniversalCamera.Instance;

    private void CheckProgress(Progress data)
    {
        data.visit = JsonUtility.FromJson<Visit>(data.json);
        Validate(data.visit);
    }

    public bool TryResume(out bool backup)
    {
        backup = false;
        if (IsSaving || IsResuming || !CanResume) return false;
        var wipe = WipeMiniGameUI.Instance;
        int maskLength = wipe ? wipe.MaskLength : 0;
        foreach (var path in new[]{FileName,FileName+".bak"})
        {
            if (!File.Exists(path)) continue;
            Progress data;
            try
            {
                data = Read(path,maskLength);
                CheckProgress(data);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Garden visit unavailable: " + e.GetType().Name);
                continue;
            }
            usedBackup = backup = path != FileName;
            primaryKnownGood = !backup;
            Restore(data);
            return true;
        }
        return false;
    }

    // 按主档、备份的顺序读取。把磁盘等待和场景恢复分开，读完文件并不意味着此刻已经能走动。
    public System.Collections.IEnumerator ResumeAsync(Action<bool,bool> completed)
    {
        if (IsSaving || IsResuming || !CanResume) { completed(false,false); yield break; }
        IsResuming = true;
        var wipe = WipeMiniGameUI.Instance;
        int maskLength = wipe ? wipe.MaskLength : 0;
        Progress data = null;
        bool backup = false;
        try
        {
            foreach (var path in new[]{FileName,FileName+".bak"})
            {
                System.Threading.Tasks.Task<Progress> job;
                try { job = System.Threading.Tasks.Task.Run(()=>File.Exists(path) ? Read(path,maskLength) : null); }
                catch (Exception e)
                {
                    Debug.LogWarning("Garden visit could not start: " + e.GetType().Name);
                    break;
                }
                // The initiating click must never also activate Start on a fast failure.
                do { yield return null; } while (!job.IsCompleted);
                try
                {
                    var candidate = job.GetAwaiter().GetResult();
                    if (candidate == null) continue;
                    CheckProgress(candidate);
                    data = candidate;
                    backup = path != FileName;
                    break;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Garden visit unavailable: " + e.GetType().Name);
                }
            }
            if (data == null || !CanResume) data = null;
            else
            {
                usedBackup = backup;
                primaryKnownGood = !backup;
                RestoreWorld(data);
                if (data.visit.era == TimeManager.TimeState.Prosperity)
                {
                    Physics.SyncTransforms();
                    var plants = FindObjectOfType<GardenBotanyRig>();
                    // On timeout, normal gameplay LateUpdate completes any remaining work before draw.
                    double until = Time.unscaledTimeAsDouble + .48;
                    while (plants && Time.unscaledTimeAsDouble < until)
                    {
                        // Entering the garden builds the last two terrain-dependent beds.
                        // Do not combine that commit with a completed preparation slice.
                        // A disabled or unavailable prewarm returns without consuming a frame.
                        double start = Time.realtimeSinceStartupAsDouble;
                        bool pending = plants.PrepareBeforeApply();
                        if (!pending && Time.realtimeSinceStartupAsDouble - start < .00025) break;
                        yield return null;
                        if (!pending) break;
                    }
                }
                EnterRestoredGarden(data.visit);
            }
        }
        finally { IsResuming = false; }
        completed(data != null,data != null && backup);
    }

    private void Restore(Progress data)
    {
        RestoreWorld(data);
        EnterRestoredGarden(data.visit);
    }

    // 先复原解谜进度和物件可见性，再落下角色。若顺序颠倒，可能把玩家放回尚未清掉的障碍里。
    private void RestoreWorld(Progress data)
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

    }

    // 在恢复完环境后再交还视角。复测时应同时检查续游首帧、第一步和紧接着打开的取景器。
    private void EnterRestoredGarden(Visit v)
    {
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
