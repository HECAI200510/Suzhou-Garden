using System;
using System.Collections.Generic;
using UnityEngine;

// Only the added door grille and the completed album respond at runtime.
// No input handlers, scene searches, event subscriptions or changes to gameplay objects.
[DisallowMultipleComponent]
public sealed class G08Study : MonoBehaviour
{
    public MeshRenderer leaf, screen;
    public Vector3 restPosition, restScale;
    public Quaternion restRotation;
    public GameObject mount;
    public MeshRenderer[] prints;

    static readonly string[] Ids = {"zhaobi_full","louchuang","duijing_ting","kuangjing","loujing","jiejing"};
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    readonly PhotoData[] selection = new PhotoData[6];
    readonly Texture2D[] previews = new Texture2D[6];
    MaterialPropertyBlock block;
    GameObject soffit;
    float nextCheck;
    int previousCount = -1;
    List<PhotoData> observed;
    bool near, loading;
    int cursor;
    readonly PhotoData[] chosen = new PhotoData[6];
    // Only the suffix that could change the six newest prints is relevant.
    readonly List<PhotoData> watched = new List<PhotoData>(8);

    Vector3 lastPosition, lastScale;
    Quaternion lastRotation;

    void OnEnable()
    {
        if (gameObject.scene.name != "level0" || !mount || !screen || prints == null || prints.Length != 6)
        {
            enabled = false;
            return;
        }
        // The rail is inset toward the reader’s right so all six photographs fit the return view.
        for (int i = 0; i < prints.Length; ++i)
            prints[i].transform.localPosition = new Vector3(.452f + (2.5f - i)*.400f,3.053f,-1.695f);
        SealRoof();
        nextCheck = 0;
        lastRotation = default;
        FollowDoor();
    }

    // The original eave has a hairline seam which casts a bright slash through the scrolls.
    // A single upward-facing shadow-only quad sits below the roof. It borrows the unit print
    // mesh and the original opaque door material; no collision, texture or visible draw.
    void SealRoof()
    {
        if (soffit) { soffit.SetActive(true); return; }
        if (!leaf || !leaf.sharedMaterial || !prints[0]) return;
        var plane = prints[0].GetComponent<MeshFilter>();
        if (!plane || !plane.sharedMesh) return;
        soffit = new GameObject("G08 Soffit", typeof(MeshFilter), typeof(MeshRenderer));
        var tr = soffit.transform;
        tr.SetParent(transform, false);
        tr.localPosition = new Vector3(.61f,3.274f,-.31f);
        tr.localRotation = Quaternion.Euler(-90,0,0);
        tr.localScale = new Vector3(6.19f,3.18f,1);
        var caster = soffit.GetComponent<MeshRenderer>();
        caster.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        caster.sharedMaterial = leaf.sharedMaterial;
        soffit.GetComponent<MeshFilter>().sharedMesh = plane.sharedMesh;
    }

    void FollowDoor()
    {
        bool visible = leaf && leaf.enabled && !leaf.forceRenderingOff && leaf.gameObject.activeInHierarchy;
        if (screen.enabled != visible) screen.enabled = visible;
        if (!visible) return;
        var door = leaf.transform;
        var p = door.position;
        var q = door.rotation;
        var s = door.lossyScale;
        if (lastPosition == p && lastRotation == q && lastScale == s) return;
        lastPosition = p;
        lastRotation = q;
        lastScale = s;
        Vector3 ratio = new Vector3(s.x/restScale.x,s.y/restScale.y,s.z/restScale.z);
        var inv = Quaternion.Inverse(restRotation);
        var delta = inv * (transform.position - restPosition);
        screen.transform.SetPositionAndRotation(p + q*Vector3.Scale(delta,ratio),q*inv*transform.rotation);
        screen.transform.localScale = ratio;
    }

    void LateUpdate()
    {
        // Keep the screen aligned even while the thumbnails are being prepared.
        if (!near && Time.unscaledTime < nextCheck) return;
        var player = Move3D.Active;
        if (!player || (player.transform.position-transform.position).sqrMagnitude >= 81f)
        {
            if (near) Release();
            near = false;
            nextCheck = Time.unscaledTime + .12f;
            return;
        }
        FollowDoor();
        near = true;
        var album = AlbumManager.Instance;
        var all = album ? album.savedPhotos : null;
        int count = all == null ? 0 : all.Count;
        if (observed != all || count != previousCount || Replaced(all, count))
        {
            observed = all;
            previousCount = count;
            SelectPhotos(all, count);
        }
        if (loading) PrepareOne();
    }

    // Restoring a save can replace an interior slot without changing either end of the list.
    bool Replaced(List<PhotoData> all, int count)
    {
        for (int i = 0; i < watched.Count; ++i)
            if (watched[i] != all[count-1-i]) return true;
        return false;
    }

    void SelectPhotos(List<PhotoData> all, int count)
    {
        watched.Clear();
        Array.Clear(chosen,0,chosen.Length);
        int found = 0;
        for (int i = count-1; count >= 6 && i >= 0 && found < chosen.Length; --i)
        {
            var photo = all[i];
            watched.Add(photo);
            if (photo == null) continue;
            int slot = Array.IndexOf(Ids,photo.photoID);
            if (slot < 0 || chosen[slot] != null) continue;
            chosen[slot] = photo;
            ++found;
        }
        if (found != chosen.Length)
        {
            ClearPrints();
            return;
        }
        cursor = 0;
        loading = true;
        for (int i = 0; i < chosen.Length; ++i)
        {
            if (selection[i] == chosen[i]) continue;
            // A re-shot image invalidates only its own slot.
            selection[i] = chosen[i];
            if (previews[i])
            {
                prints[i].SetPropertyBlock(null);
                Destroy(previews[i]);
                previews[i] = null;
            }
        }
    }

    void PrepareOne()
    {
        try
        {
            // Decode(false) invokes Unity's JPEG upload. Budget one upload per rendered frame.
            while (cursor < previews.Length && previews[cursor]) ++cursor;
            if (cursor < previews.Length)
            {
                int i = cursor++;
                var texture = previews[i] = selection[i].Decode(false);
                if (!texture) { ClearPrints(); return; }
                float scale = Mathf.Min(.371f/texture.width,.197f/texture.height);
                prints[i].transform.localScale = new Vector3(texture.width*scale,texture.height*scale,1);
                if (block == null) block = new MaterialPropertyBlock();
                block.SetTexture(BaseMap,texture);
                prints[i].SetPropertyBlock(block);
                block.Clear();
                while (cursor < previews.Length && previews[cursor]) ++cursor;
            }
            if (cursor < previews.Length)
            {
                if (mount.activeSelf) mount.SetActive(false);
                return;
            }
            loading = false;
            if (!mount.activeSelf) mount.SetActive(true);
        }
        catch (Exception ex)
        {
            ClearPrints();
            Debug.LogWarning("G08 thumbnails unavailable: " + ex.GetType().Name);
        }
    }

    void ClearPrints()
    {
        loading = false;
        cursor = 0;
        if (mount && mount.activeSelf) mount.SetActive(false);
        if (block != null) block.Clear();
        for (int i = 0; i < previews.Length; ++i)
        {
            if (previews[i])
            {
                if (prints != null && i < prints.Length && prints[i]) prints[i].SetPropertyBlock(null);
                Destroy(previews[i]);
            }
            previews[i] = null;
            selection[i] = chosen[i] = null;
        }
    }

    void Release()
    {
        ClearPrints();
        watched.Clear();
        observed = null;
        previousCount = -1;
    }
    void OnDisable()
    {
        if (soffit) soffit.SetActive(false);
        near = false;
        Release();
    }
}
