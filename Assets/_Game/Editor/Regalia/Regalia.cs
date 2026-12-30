using System;
using System.IO;
using System.Linq;
using TowerTrials;
using UnityEditor;
using UnityEngine;
using static System.Math;
using Object=UnityEngine.Object;

public static partial class Regalia
{
    const string Art="Assets/_Game/Art/Regalia";
    const string World="Assets/_Game/Resources/Regalia";
    static Material finish;

    [MenuItem("Tower Trials/Rebuild Regalia art")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Rebuild art in Edit Mode.");
        var catalog=HeroCenterCatalog.Load();
        if(!catalog)throw new InvalidOperationException("Set up Hero Center first.");
        Directory.CreateDirectory(Art);Directory.CreateDirectory(World);AssetDatabase.Refresh();
        var shader=Shader.Find("TowerTrials/Regalia");
        if(!shader || ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Regalia shader unavailable.");
        string path=Art+"/Enamel.mat";
        finish=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!finish)
        {
            finish=new Material(shader);
            AssetDatabase.CreateAsset(finish,path);
        }
        bool asyncBefore=ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation=false;
            for(int i=0;i<4;i++)Citadel(i);
            for(int i=0;i<3;i++)Guard(i);
            Solid(Podium(),"Podium",World);
            var sources=HeroCenterSetup.CreateSkins();
            catalog.weaponMaterial=finish;
            foreach(var item in catalog.equipment)
            {
                int index=Array.FindIndex(sources,s=>s.id==item.id);
                item.prefab=index>=0?Knight(sources[index],index):Solid(Armory(item.id),item.id,Art);
                item.gripPoint=item.slot==EquipmentSlot.Armor?V(0,0,-.211):Vector3.zero;
                item.icon=Icon(item.id,item.prefab,index>=0);
            }
            HeroCenterSetup.MeasureStandingPoses(catalog);
            foreach(var chest in catalog.chests)
                chest.icon=Icon(chest.id,Solid(Coffer((int)chest.rarity),chest.id,Art));
            Interface(catalog);
            Verify(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("Regalia art complete.");
        }
        finally{ShaderUtil.allowAsyncCompilation=asyncBefore;}
    }

    // Check the same resource names and pivot contracts used by the live tower.
    [MenuItem("Tower Trials/Verify Regalia art")]
    public static void VerifyArt()=>Verify(HeroCenterCatalog.Load());

    static void Verify(HeroCenterCatalog catalog)
    {
        void CheckModel(GameObject root,string id)
        {
            if(!root)throw new InvalidOperationException("Missing model "+id);
            var parts=root.GetComponentsInChildren<Renderer>();
            if(parts.Length==0)throw new InvalidOperationException("Empty model "+id);
            foreach(var part in parts)
            {
                if(part.GetComponent<Cloth>())continue;
                var mesh=part is SkinnedMeshRenderer skin?skin.sharedMesh:part.GetComponent<MeshFilter>().sharedMesh;
                if(!mesh || mesh.vertexCount==0 || mesh.colors32.Length!=mesh.vertexCount ||
                    part.sharedMaterial!=catalog.weaponMaterial)
                    throw new InvalidOperationException("Invalid painted mesh on "+id+"/"+part.name);
            }
        }
        foreach(var item in catalog.equipment)
        {
            CheckModel(item.prefab,item.id);
            if(!item.icon)throw new InvalidOperationException("Missing thumbnail "+item.id);
        }
        foreach(var chest in catalog.chests)
        {
            CheckModel(AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/"+chest.id+".prefab"),chest.id);
            if(!chest.icon)throw new InvalidOperationException("Missing chest art "+chest.id);
        }
        foreach(var button in new[]{catalog.primaryButton,catalog.secondaryButton,catalog.beveledButton})
            if(!button || button.border==Vector4.zero)throw new InvalidOperationException("Missing sliced button art");
        CheckModel(Resources.Load<GameObject>("Regalia/Podium"),"Podium");
        for(int i=0;i<4;i++)
            foreach(var key in new[]{"TowerRoom","TowerFoundation","HeroBalcony","TowerCrown"})
                CheckModel(Resources.Load<GameObject>("Regalia/"+key+i),key+i);
        for(int i=0;i<3;i++)
        {
            var guard=Resources.Load<GameObject>("Regalia/Goblin"+i);
            CheckModel(guard,"Goblin"+i);
            foreach(var part in new[]{"Goblin head","Club handle","Tunic","Goblin leg","Goblin leg.001"})
                if(!guard.transform.Find(part))throw new InvalidOperationException("Missing guard part "+i+"/"+part);
        }
        Debug.Log("PASS: Regalia meshes, materials, thumbnails, guard pivots and button borders.");
    }

    static GameObject Save(GameObject root,string dir)
    {
        var prefab=PrefabUtility.SaveAsPrefabAsset(root,dir+"/"+root.name+".prefab");
        if(!prefab)throw new InvalidOperationException("Cannot save "+root.name);
        return prefab;
    }

    static void Attach(GameObject root,Form f,string name)
    {
        root.AddComponent<MeshFilter>().sharedMesh=f.Bake(name);
        root.AddComponent<MeshRenderer>().sharedMaterial=finish;
    }

    static GameObject Solid(Form f,string name,string dir)
    {
        var root=new GameObject(name);
        try{Attach(root,f,name);return Save(root,dir);}
        finally{Object.DestroyImmediate(root);}
    }

    static Sprite Icon(string id,GameObject prefab,bool hero=false)=>
        HeroCenterSetup.BakeIcon(id,prefab,hero,Art);

    static void Interface(HeroCenterCatalog catalog)
    {
        catalog.primaryButton=Button("Sun gold",0);
        catalog.beveledButton=Button("Blue enamel",1);
        catalog.secondaryButton=Button("Slate tile",2);
        catalog.slotFrame=catalog.secondaryButton;
        var crest=new Form();
        Helmet(crest,0);
        catalog.heroIcon=Icon("Crest",Solid(crest,"Crest",Art));
        catalog.armorIcon=catalog.Find("armor.sentinel").icon;
        catalog.shopIcon=catalog.chests[3].icon;
        catalog.dailyIcon=catalog.chests[1].icon;
        var coin=new Form();
        coin.Rod(V(0,0,-.079),V(0,0,.064),.5,.5,Brass,16);
        coin.Rod(V(0,0,.064),V(0,0,.088),.405,.401,Bronze,16);
        coin.Rod(V(0,0,.088),V(0,0,.093),.357,.357,Brass,16);
        coin.Leaf(V(0,-.31,.097),V(0,.314,.097),.189,.088,Light,0xe18a15);
        catalog.goldIcon=Icon("Sun",Solid(coin,"Sun",Art));
        var gem=new Form();
        gem.Turn(0,0,7,(-.441,.001,.001,0,0x0488bb),(.137,.527,.527,0,0x12c9ea),
            (.313,.312,.312,0,0x7ff9ff),(.34,.223,.223,0,0xe2ffff));
        catalog.gemIcon=Icon("Crystal",Solid(gem,"Crystal",Art));
        var cog=new Form();
        for(int i=0;i<8;i++)
        {
            Vector3 p=V(Cos(i*Tau/8),Sin(i*Tau/8),0);
            cog.Rod(p*.26f,p*.499f,.1,.092,Light,6);
        }
        cog.Rod(V(0,0,-.071),V(0,0,.093),.392,.392,Light,16);
        cog.Rod(V(0,0,.093),V(0,0,.121),.186,.186,Ink,16);
        catalog.settingsIcon=Icon("Cog",Solid(cog,"Cog",Art));
    }

    // Chamfered corners, raised metal lip and inset enamel. Straight edges through
    // the middle stretch cleanly from a square icon key to the full-width CTA.
    static Sprite Button(string name,int style)
    {
        const int w=128,h=96;
        var pixels=new Color32[w*h];
        bool gold=style==0, tile=style==2;
        Color C(int hex){var c=Paint(hex);c.a=255;return c;}
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            double u=Min(x,w-1-x)+.5,v=Min(y,h-1-y)+.5;
            double d=Min(Min(u,v),(u+v-(tile?9:13))*.7071);
            if(d<0)continue;
            float t=(float)y/h;
            Color face=Color.Lerp(C(gold?0xe89732:tile?0x142339:0x16344b),C(gold?0xffdf79:tile?0x304762:0x336579),t);
            float light=Mathf.SmoothStep(0,1,t);
            Color edge=Color.Lerp(C(0xb37238),C(0xffebac),light);
            Color bevel=Color.Lerp(C(gold?0xbf6522:0x0a1c2d),C(gold?0xfff2a7:0x678196),light);
            Color color=d<2?C(0x101827):d<4?edge:d<6?C(gold?0xb26724:0x513b31):
                d<9?bevel:d<11?C(gold?0xf9b843:0x132a3d):face;
            if(!tile && Abs(u-16)+Abs(v-16)<4.25)color=C(gold?0xbc7024:0xfcd691);
            if(!tile && Abs(u-16)+Abs(v-16)<2.25)color=C(gold?0xffed9b:0xb47338);
            color.a=Mathf.Clamp01((float)d);
            pixels[x+y*w]=color;
        }
        var image=new Texture2D(w,h,TextureFormat.RGBA32,false);
        image.SetPixels32(pixels);image.Apply();
        string path=Art+"/"+name+".png";
        File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;
        imp.spriteBorder=Vector4.one*24;imp.alphaIsTransparency=true;imp.mipmapEnabled=false;
        imp.npotScale=TextureImporterNPOTScale.None;imp.textureCompression=TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
