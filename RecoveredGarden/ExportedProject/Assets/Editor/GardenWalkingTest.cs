using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

// Editor-only route probe. Search uses the live player collider. Each selected
// path is replayed continuously from its own start with no mid-path warps.
public static class GardenWalkingTest
{
    private struct Key : IEquatable<Key>
    {
        public int x,y,z;
        public Key(Vector3 p)
        {
            x=Mathf.RoundToInt(p.x/.24f);
            y=Mathf.RoundToInt(p.y/.18f);
            z=Mathf.RoundToInt(p.z/.24f);
        }
        public override int GetHashCode()=>unchecked((x*1777+y)*6967+z);
        public override bool Equals(object o)=>o is Key other && Equals(other);
        public bool Equals(Key other)=>other.x==x && other.y==y && other.z==z;
    }

    private class Node
    {
        public Vector3 pos,delta;
        public Node prev;
        public float cost,score;
        public int id;
    }
    private static readonly List<string> log=new List<string>();
    private static readonly List<Vector3> dirs=new List<Vector3>();
    private static Move3D visitor;
    private static CharacterController body;
    private static int failed,verified;
    private static string Report => GardenTerrainSurvey.Output("walking.txt");

    private static void Set(Vector3 p)
    {
        body.enabled=false;
        visitor.transform.position=p;
        body.enabled=true;
    }

    private static bool Step(Vector3 d)
    {
        // Eight movement ticks at 2 m/s. Settle on downward steps just as a
        // grounded character does. No jumping or obstacle removal within a leg.
        var start=visitor.transform.position;
        int ticks=Mathf.Max(1,Mathf.CeilToInt(d.magnitude/.044f));
        var movement=d/ticks;
        for(int i=0;i<ticks;i++) body.Move(movement+Vector3.down*.041f);
        for(int i=0;i<14 && !body.isGrounded;i++) body.Move(Vector3.down*.055f);
        Vector3 end=visitor.transform.position;
        return body.isGrounded && Mathf.Abs(end.y-start.y)<.71f &&
            visitor.WaterDepth<=Move3D.DeepWater && Vector3.Dot(end-start,d.normalized)>.093f;
    }

    private static bool Focus(Behaviour item)
    {
        visitor.SendMessage("UpdateFocus");
        return ReferenceEquals(item,visitor.CurrentAction);
    }

    private static bool Walk(string name,Behaviour item)
    {
        if(!item || !item.isActiveAndEnabled || !item.TryGetComponent<Collider>(out var col) || !col.enabled)
        {
            Line("MISS "+name+" (inactive)");
            failed++;
            return false;
        }
        var start=visitor.transform.position;
        var goal=col.bounds;
        var closed=new HashSet<Key>();
        var costs=new Dictionary<Key,float>();
        float Distance(Vector3 p)=>Mathf.Sqrt(goal.SqrDistance(p));
        int id=0;
        var open=new SortedSet<Node>(Comparer<Node>.Create((a,b)=>a.score!=b.score?a.score.CompareTo(b.score):a.id.CompareTo(b.id)));
        var root=new Node{pos=start,id=++id};
        open.Add(root);
        Node nearest=root,win=null;
        float best=Distance(start);
        while(open.Count>0 && closed.Count<3600)
        {
            var a=open.Min;
            open.Remove(a);
            var here=new Key(a.pos);
            if(!closed.Add(here))continue;
            float proximity=Distance(a.pos);
            if (proximity<best){nearest=a;best=proximity;}
            if(proximity<1.15f)
            {
                Set(a.pos);
                if (Focus(item)) {win=a;break;}
            }
            foreach(var d in dirs)
            {
                if(closed.Contains(new Key(a.pos+d)))continue;
                Set(a.pos);
                if (!Step(d)) continue;
                var p=visitor.transform.position;
                var k=new Key(p);
                float cost=a.cost+Vector3.Distance(a.pos,p);
                if (closed.Contains(k)|| (costs.TryGetValue(k,out var old) && old<=cost+.02f)) continue;
                costs[k]=cost;
                open.Add(new Node{pos=p,delta=d,prev=a,cost=cost,id=++id,score=cost+Distance(p)*1.48f});
            }
        }
        Set(start);
        if(win==null)
        {
            Line("MISS "+name+" from "+start.ToString("F2")+" nearest "+nearest.pos.ToString("F2")+
                " gap "+best.ToString("F2")+" tried "+closed.Count+" target "+goal.center.ToString("F2"));
            failed++;
            return false;
        }
        var path=new List<Vector3>();
        for(var step=win;step.prev!=null;step=step.prev)path.Add(step.delta);
        path.Reverse();
        int steps=0;
        foreach(var d in path){Step(d);steps++;}
        bool ok=Focus(item);
        var actual=visitor.transform.position;
        Line((ok?"WALK ":"REPLAY FAILED ")+name+" from "+start.ToString("F2")+" to "+actual.ToString("F2")+
            " length "+win.cost.ToString("F1")+" m, "+steps+" steps, tried "+closed.Count);
        if(ok) verified++;
        else {failed++;Set(start);}
        return ok;
    }

    private static void At(Vector3 point)
    {
        Set(point+Vector3.up*.08f);
        body.Move(Vector3.down*.03f);
        for(int i=0;i<18&&!body.isGrounded;i++)body.Move(Vector3.down*.035f);
    }

    private static void Line(string value)
    {
        log.Add(value);
        File.WriteAllLines(Report,log);
    }

    private static void Era(TimeManager.TimeState state)
    {
        if(TimeManager.Instance.CurrentState!=state) TimeManager.Instance.ApplyState(state);
        Physics.SyncTransforms();
    }

    private static void Pick(string code)
    {
        var pickup=Object.FindObjectsOfType<ItemPickup>().FirstOrDefault(p=>p.itemToAdd && p.itemToAdd.id==code);
        if (Walk("pickup "+code,pickup))
        {
            // Match normal removal immediately inside this synchronous simulation.
            pickup.OnInteract();
            pickup.enabled=false;
            pickup.GetComponent<Collider>().enabled=false;
        }
    }

    private static void Repair(string code)
    {
        var task=Object.FindObjectsOfType<FragmentCombineInteract>().FirstOrDefault(r=>r.requiredFragments.Any(p=>p && p.id==code));
        if (!Walk("repair "+code,task))return;
        if (task.requiredFragments.All(p=>InventoryManager.Instance.HasItem(p)))
        {
            foreach(var p in task.requiredFragments)InventoryManager.Instance.RemoveItem(p);
            task.RevealModel();
            task.gameObject.SetActive(false);
            task.GetComponent<Collider>().enabled=false;
            Physics.SyncTransforms();
        }
    }

    private static void TestQuay(TimeManager.TimeState state)
    {
        Era(state);
        var flight=GameObject.Find(GardenQuay.ObjectName);
        if(!flight)throw new Exception("No pavilion steps in scene.");
        var start=flight.transform.TransformPoint(0,.72f,-3.62f);
        At(start);
        float from=visitor.transform.position.y;
        var stride=flight.transform.forward*.04f;
        float maxDepth=visitor.WaterDepth;
        for(int i=0;i<100;i++)
        {
            body.Move(stride+Vector3.down*.041f);
            maxDepth=Mathf.Max(maxDepth,visitor.WaterDepth);
        }
        var top=visitor.transform.position;
        for(int i=0;i<100;i++)body.Move(-stride+Vector3.down*.041f);
        var end=visitor.transform.position;
        bool ok=top.y>1.58f && top.y<1.98f && from<.87f && end.y<.87f &&
            flight.transform.InverseTransformPoint(top).z>.1f && Vector3.Distance(end,start)<.27f && maxDepth<=Move3D.DeepWater;
        Line("PAVILION "+state+" "+(ok?"up and down":"CHECK")+" start "+from.ToString("F3")+
            " crest "+top.ToString("F3")+" returned "+end.ToString("F3")+" deepest "+maxDepth.ToString("F3"));
        if(!ok)failed++;
    }

    public static int Verify()
    {
        if(!Application.isPlaying || !Application.isBatchMode)return 0;
        var clock=TimeManager.Instance;
        visitor=Move3D.Active;
        body=visitor.controller;
        var orig=visitor.transform.position;
        var startEra=clock.CurrentState;
        verified=failed=0;
        dirs.Clear();log.Clear();
        for (int j=0;j<8;j++)dirs.Add(Quaternion.Euler(0,j*45,0)*Vector3.forward*.32f);
        try
        {
            Line("Editor controller traversal, walking only. Each leg is replayed with CharacterController.Move.");
            Line("The start, landing, summit and courtyard use the actual tour transition endpoints. The guide moves independently.");
            Line("Player radius "+(body.radius*visitor.transform.lossyScale.x).ToString("F3")+
                " h "+(body.height*visitor.transform.lossyScale.y).ToString("F3")+
                " step "+(body.stepOffset*visitor.transform.lossyScale.y).ToString("F3"));
            TestQuay(TimeManager.TimeState.Decay);
            TestQuay(TimeManager.TimeState.Prosperity);
            At(new Vector3(1.79f,.72f,9.64f));
            Pick("tool_clean");
            Era(TimeManager.TimeState.Decay);
            var wall=Object.FindObjectOfType<AlembicPhotoEventListener>();
            if(wall){wall.obj.SetActive(true);wall.gameObject.SetActive(false);}
            foreach(var vine in Object.FindObjectsOfType<PhotoDestroyEventListener>())vine.gameObject.SetActive(false);
            var entry=Object.FindObjectsOfType<RubbleInteraction>().First(r=>r.requiredTool && r.requiredTool.id=="tool_clean");
            if(Walk("entry",entry) && InventoryManager.Instance.HasItem(entry.requiredTool))
            {entry.OnInteract();entry.GetComponent<Collider>().enabled=false;entry.gameObject.SetActive(false);}
            Physics.SyncTransforms();
            foreach(int n in new[]{1,3,2,6,4,5,7})Pick("fragment0"+n);
            Repair("fragment01");
            Pick("stone");
            Pick("suipian1");
            Pick("suipian");
            Repair("suipian");
            Pick("stone1");
            Repair("stone");
            Pick("leg");
            Repair("leg");
            Era(TimeManager.TimeState.Prosperity);
            Pick("budding_branch");
            Era(TimeManager.TimeState.Decay);
            Repair("budding_branch");
            Walk("plaque",Object.FindObjectOfType<PlaqueWipeInteraction>());
            Walk("boat",Object.FindObjectOfType<BoatTimelineInteract>());
            At(new Vector3(-3.72f,1.64f,-65.25f));
            Pick("fenweizhu");Pick("lanhua");Pick("heisong");Pick("zhuzi");
            Repair("zhuzi");Repair("fenweizhu");Repair("lanhua");Repair("heisong");
            foreach(var p in Object.FindObjectsOfType<RotatePuzzleInteraction>().OrderBy(p=>p.isSequential))
                if(Walk(p.isSequential?"sundial":"gate discs",p))
                {
                    if (p.obj) p.obj.SetActive(false);
                    Physics.SyncTransforms();
                }
            At(new Vector3(3.48f,16.36f,-122.10f));
            Era(TimeManager.TimeState.Prosperity);
            Pick("tool_clean1");
            Era(TimeManager.TimeState.Decay);
            foreach(var barrier in Object.FindObjectsOfType<RubbleInteraction>().Where(r=>r.requiredTool &&
                r.requiredTool.id=="tool_clean1").OrderBy(r=>r.transform.position.x))
                if(Walk("vine "+barrier.name,barrier)){barrier.gameObject.SetActive(false);Physics.SyncTransforms();}
            Walk("study exit",Object.FindObjectOfType<TeleportInteract>());
            At(new Vector3(5.04f,1.87f,-129.83f));
            var door=Object.FindObjectOfType<PlayAnimationInteract>();
            if (Walk("study door",door)){door.RestoreOpen();Physics.SyncTransforms();}
            Walk("book",Object.FindObjectOfType<VideoReadInteract>());
            Line("Verified "+verified+", unreached "+failed);
            Debug.Log("GARDEN_WALK verified="+verified+" unreached="+failed);
            return failed;
        }
        finally
        {
            Set(orig);
            Era(startEra);
        }
    }
}
