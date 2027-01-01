using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;

// Fixed ground shared by the isolated photo players.
public sealed class Pavement : MonoBehaviour {
    Mesh plane;
    Material asphalt, paint;
    Texture2D texture;
    GameObject marks;
    string scenePath;
    public bool Matches(string path)=>String.Equals(scenePath,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase);
    bool showMarks=true, ready;
    const float Height=1.55f;

    public static Pavement Attach(Transform photo,string[] args) {
        int flag=Array.IndexOf(args,"-roadTexture");
        if(flag<0 || flag+1>=args.Length)return null;
        int scene=Array.IndexOf(args,"-sceneFile");
        if(scene<0 || scene+1>=args.Length)return null;
        var node=new GameObject("Fixed pavement");
        node.transform.SetParent(photo,false);
        node.transform.localScale=Vector3.one/.42f;
        var surface=node.AddComponent<Pavement>();
        surface.scenePath=Path.GetFullPath(args[scene+1]);
        surface.Init(args[flag+1]);
        surface.gameObject.SetActive(false);
        return surface;
    }
    void Init(string path) {
        var bytes=File.ReadAllBytes(path);
        texture=new Texture2D(2,2,TextureFormat.RGBA32,true,false);
#if MEADOW
        if(!ImageConversion.LoadImage(texture,bytes,true) || texture.width!=1706 || texture.height!=1280)
            throw new InvalidDataException("Expected the calibrated meadow texture");
#else
        if(!ImageConversion.LoadImage(texture,bytes,true) || texture.width!=1280 || texture.height!=1706)
            throw new InvalidDataException("Expected the calibrated portrait source");
#endif
        texture.wrapMode=TextureWrapMode.Clamp;
        texture.filterMode=FilterMode.Trilinear;
        texture.anisoLevel=8;
        QualitySettings.anisotropicFiltering=AnisotropicFiltering.ForceEnable;
        asphalt=new Material(Resources.Load<Shader>("Pavement"));
        asphalt.mainTexture=texture;
        plane=new Mesh { name="Fixed road" };
#if MEADOW
        plane.vertices=new[]{new Vector3(-85,-Height,-3),new Vector3(-85,-Height,66),
                             new Vector3(85,-Height,66),new Vector3(85,-Height,-3)};
#else
        plane.vertices=new[]{new Vector3(-4,-Height,0),new Vector3(-4,-Height,32),
                             new Vector3(4,-Height,32),new Vector3(4,-Height,0)};
#endif
        plane.triangles=new[]{0,1,2,0,2,3};
        plane.RecalculateBounds();
        gameObject.AddComponent<MeshFilter>().sharedMesh=plane;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial=asphalt;
        paint=new Material(Resources.Load<Shader>("Marker"));
        paint.SetColor("_Tint",new Color(.04f,.95f,.82f,1));
        marks=new GameObject("Independent floor references");
        marks.transform.SetParent(transform,false);
        Cross(-.38f,2.45f,.085f);
        Cross(.55f,6.8f,.16f);
        Cross(-.52f,12,.24f);
        Debug.Log($"PAVEMENT meshReady=True mipmaps={texture.mipmapCount} marks=True");
        ready=true;
    }
    void Cross(float x,float z,float width) {
        for(int i=0;i<2;i++) {
            var bar=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(marks.transform,false);
            bar.transform.localPosition=new Vector3(x,-Height+.003f,z);
            bar.transform.localScale=new Vector3(i==0?width:.15f*width,.004f,i==1?width:.15f*width);
            bar.GetComponent<Renderer>().sharedMaterial=paint;
        }
    }
    public Vector3 Origin(Vector3 head) {
        var sources=new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(sources);
        bool floor=sources.Exists(s=>s.running &&
            (s.GetTrackingOriginMode() & TrackingOriginModeFlags.Floor)!=0);
        bool useFloor=floor && head.y>.85f && head.y<2.3f;
        if(useFloor)head.y=Height;
        Debug.Log($"PAVEMENT floorOrigin={floor} floorAligned={useFloor}");
        return head;
    }
    public void Sync(bool visible,bool immersive) {
        if(!ready)return;
        if(Application.isFocused && Keyboard.current?.fKey.wasPressedThisFrame==true) {
            showMarks=!showMarks;
            Debug.Log("PAVEMENT marks="+showMarks);
        }
        gameObject.SetActive(visible);
        marks.SetActive(showMarks && !immersive);
    }
    void OnDestroy() {
        Destroy(plane); Destroy(asphalt); Destroy(paint); Destroy(texture);
    }
}
