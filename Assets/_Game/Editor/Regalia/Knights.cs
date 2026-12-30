using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using TowerTrials;
using static System.Math;

public static partial class Regalia
{
    // Surcoat, enamel, highlight, trim, scarf, lantern.
    static readonly int[][] Dyes={
        new[]{0x123942,0x147063,0x48b688,Brass,0xd94833,0xbfff89},
        new[]{0x243864,0x4883bb,0xbcecff,Silver,0x3acfdc,0x73ffff},
        new[]{0x353342,0x615b69,0xada697,0xe59a50,0x9d3742,0xffb13f},
        new[]{0x20192e,0x413955,0x786888,Brass,0xdb283c,0xff7744},
        new[]{0x132d49,0x16507b,0x2badbf,Light,0x26d9ba,0x64fbff},
        new[]{0x3c2029,0x93412f,0xe97b34,0xffca7b,0x29715e,0xffe78c}
    };

    static GameObject Knight(HeroEquipment skin,int style)
    {
        var root=UnityEngine.Object.Instantiate(skin.prefab);
        root.name=skin.id;
        try
        {
            root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var skeleton=root.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
            Transform Joint(string name)=>skeleton["CC_Base_"+name];
            Vector3 Position(string name)=>root.transform.InverseTransformPoint(Joint(name).position);
            // Reuse animation and the simulated cloak alone, no old visible body or props.
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if(r.TryGetComponent<Cloth>(out _)) continue;
                r.TryGetComponent<MeshFilter>(out var old);
                UnityEngine.Object.DestroyImmediate(r);
                if(old) UnityEngine.Object.DestroyImmediate(old);
            }
            var animator=root.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController=HeroCenterCatalog.Load().armedAnimatorController;
            var f=new Form();
            var dye=Dyes[style];
            int dark=dye[0], mid=dye[1], bright=dye[2], trim=dye[3], cloth=dye[4], eye=dye[5];
            double build=style==2?1.13:style==5?.91:1;
            f.Bind(Joint("Hip"));
            f.Turn(0,0,12,(.49,.232*build,.166,0,dark),(.526,.245*build,.165,0,trim),
                (.633,.222*build,.15,0,mid),(.697,.2,.14,0,dark),(.75,.19,.143,0,Leather));
            f.Box(V(0,.704,.15),.15,.087,.053,trim,.012);
            f.Gem(V(0,.709,.18),.037,.042,cloth);
            for(int s=-1;s<=1;s+=2) f.Leaf(V(.104*s,.659,.147),V(.148*s,.445,.171),.085,.023,mid,dark);
            f.Bind(Joint("Spine01"));
            f.Turn(0,0,12,(.725,.17,.133,0,dark),(.815,.177,.146,0,Ink),(.888,.192,.146,0,dark),(.953,.214,.16,0,mid));
            for(int n=0;n<3;n++) f.Box(V(0,.781+n*.053,.145),.22+n*.025,.036,.037,n==0?Bronze:mid,.008);
            f.Bind(Joint("Spine02"));
            f.Turn(0,0,12,(.87,.16,.163,0,trim),(.9,.199*build,.188,0,trim),(.999,.245*build,.211,0,mid),
                (1.079,.251*build,.192,0,bright),(1.137,.182,.133,0,mid));
            foreach(int s in new[]{-1,1})
            {
                f.Leaf(V(0,.925,.224),V(s*.225,1.087,.105),.06,.025,trim,Bronze);
                f.Leaf(V(0,.907,.219),V(s*.19,.983,.158),.027,.025,bright,mid);
            }
            f.Gem(V(0,1.01,.224),.076,.105,trim);
            f.Gem(V(0,1.01,.251),.045,.066,eye);
            f.Turn(0,0,12,(1.066,.171,.15,0,dark),(1.111,.239,.205,0,cloth),
                (1.146,.221,.215,0,cloth),(1.196,.233,.192,0,cloth),(1.23,.15,.15,0,dark));
            foreach(int side in new[]{-1,1})
            {
                string sideName=side<0?"L_":"R_";
                Vector3 Pt(string part)=>Position(sideName+part);
                void Bind(string part)=>f.Bind(Joint(sideName+part));
                var knee=Pt("Calf");var ankle=Pt("Foot");
                Bind("Thigh");
                f.Rod(Pt("Thigh"),knee,.111,.084,dark);
                Bind("Calf");
                f.Rod(knee,ankle,.09,.073,Ink);
                f.Rod(Vector3.Lerp(knee,ankle,.2f),ankle,.109,.081,mid);
                f.Rod(Vector3.Lerp(knee,ankle,.17f),Vector3.Lerp(knee,ankle,.27f),.114,.109,trim);
                f.Orb(knee+V(0,0,.051),.105,.098,.085,bright,8);
                f.Leaf(knee+V(0,-.125,.098),knee+V(0,.09,.114),.082,.052,mid,dark);
                Bind("Foot");
                // The weapon-side boot sits higher in the armed stance.
                if (side>0)
                    ankle.y-=style==0 || style==5 ? .076f : style==3 ? .034f : .050f;
                f.Box(ankle+V(0,-.016,.06),.197,.079,.312,Ink,.02);
                f.Box(ankle+V(0,.045,.065),.197,.131,.307,dark,.04);
                f.Box(ankle+V(0,.036,.157),.202,.103,.147,mid,.027);
                f.Box(ankle+V(0,.026,.222),.158,.028,.021,trim,.006);
                var shoulder=Pt("Upperarm");var elbow=Pt("Forearm");var wrist=Pt("Hand");
                Bind("Upperarm");
                f.Rod(shoulder,elbow,.085,.075,dark);
                double size=style==2?.172:.143;
                var cap=shoulder+V(.052*side,0,0);
                f.Orb(cap,size,size*.88,size*1.05,mid,8);
                f.Orb(cap+V(0,.021,0),size*1.05,size*.81,size*1.09,trim,8);
                f.Orb(cap+V(0,.045,0),size*.97,size*.775,size*1.05,bright,8);
                f.Gem(cap+V(0,.03,size*1.04),.045,.057,trim);
                if(style!=5) f.Leaf(cap+V(-side*.086,.066,.052),cap+V(side*.125,.171,0),.064,.05,bright,mid);
                Bind("Forearm");
                f.Orb(elbow,.081,.081,.081,Ink,8);
                f.Rod(elbow,wrist,.094,.078,mid);
                f.Rod(elbow,Vector3.Lerp(elbow,wrist,.16f),.107,.106,trim);
                f.Rod(Vector3.Lerp(elbow,wrist,.75f),wrist,.096,.091,dark);
                f.Rod(Vector3.Lerp(elbow,wrist,.87f),wrist,.098,.097,trim);
                Bind("Hand");
                f.Rod(wrist,Pt("Mid1"),.074,.083,Leather);
                f.Orb(Vector3.Lerp(wrist,Pt("Mid1"),.8f),.092,.096,.094,dark,8);
                for(int j=-1;j<2;j++)
                    f.Orb(Vector3.Lerp(wrist,Pt("Mid1"),.96f)+V(0,-.027,j*.049),.06,.058,.034,mid,6);
            }
            f.Bind(Joint("Head"));
            Helmet(f,style);
            var skinMesh=new GameObject("Harness").AddComponent<SkinnedMeshRenderer>();
            skinMesh.transform.SetParent(root.transform,false);
            skinMesh.sharedMesh=f.Bake(skin.id,root.transform);
            skinMesh.bones=f.bones.ToArray();
            skinMesh.rootBone=root.transform;
            skinMesh.localBounds=new Bounds(V(0,.95,0),V(2.7,2.7,2.7));
            skinMesh.sharedMaterial=finish;
            return Save(root,Art);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static void Helmet(Form f,int style)
    {
        int[] d=Dyes[style];
        int dark=d[0],mid=d[1],bright=d[2],trim=d[3],cloth=d[4],eye=d[5];
        f.Turn(0,-.02,16,(1.162,.172,.165,0,dark),(1.214,.244,.221,0,dark),(1.338,.287,.274,0,mid),
            (1.459,.296,.287,0,mid),(1.547,.266,.265,-.01,bright),(1.636,.182,.205,-.029,mid),
            (1.684,.055,.1,-.046,bright));
        f.Orb(V(0,1.352,.139),.237,.17,.153,Void,16);
        foreach(int s in new[]{-1,1})
        {
            Vector3 P(double x,double y,double z)=>V(s*x,y,z);
            // Curved brim and tapering cheek guards leave the glowing eyes readable in profile.
            f.Face(trim,P(0,1.423,.314),P(.175,1.478,.248),P(.17,1.516,.246),P(0,1.463,.31));
            f.Face(trim,P(.175,1.478,.248),P(.281,1.481,.084),P(.272,1.521,.084),P(.17,1.516,.246));
            f.Face(bright,P(0,1.463,.31),P(.17,1.516,.246),P(.14,1.586,.195),P(0,1.673,.043));
            f.Face(mid,P(.17,1.516,.246),P(.272,1.521,.084),P(.14,1.586,.195));
            f.Face(mid,P(.151,1.308,.263),P(.185,1.478,.244),P(.277,1.48,.099),P(.254,1.252,.105));
            f.Face(dark,P(.151,1.308,.263),P(.254,1.252,.105),P(.132,1.161,.206));
            f.Leaf(P(.136,1.172,.216),P(.198,1.484,.247),.034,.025,trim,Bronze);
            f.Orb(P(.092,1.366,.272),.038,.056,.019,Lit(eye),10);
            f.Orb(P(.087,1.383,.289),.011,.019,.006,Lit(0xfffee7),6);
            f.Face(dark,P(.008,1.296,.312),P(.182,1.324,.238),P(.124,1.201,.207),P(0,1.16,.274));
            f.Leaf(P(0,1.174,.281),P(.161,1.324,.252),.021,.015,mid,bright);
            f.Orb(P(.271,1.383,.02),.055,.097,.095,trim,10);
            f.Orb(P(.308,1.383,.02),.033,.064,.061,dark,8);
            switch(style)
            {
                case 0: // forked antlers and oak leaves
                    f.Rod(P(.246,1.493,.048),P(.376,1.65,.009),.059,.044,Bronze);
                    f.Rod(P(.376,1.65,.009),P(.333,1.837,-.041),.045,0,Light);
                    f.Rod(P(.358,1.624,.02),P(.498,1.722,.021),.042,0,Brass);
                    for(int i=0;i<3;i++) f.Leaf(P(.235,1.407+i*.041,.141),P(.422-i*.016,1.465+i*.077,.01),.048,.037,bright,mid);
                    break;
                case 1: // jagged ice diadem
                    for(int i=0;i<3;i++) f.Leaf(P(.12+i*.059,1.48,.227-i*.061),P(.166+i*.128,1.856-i*.079,.019),.078,.067,0xd9fdff,0x52c1ee);
                    f.Leaf(P(.203,1.4,.211),P(.303,1.117,.182),.055,.05,Silver,Steel);
                    break;
                case 2: // squared ram horns
                    f.Rod(P(.23,1.45,0),P(.387,1.519,0),.105,.114,Bronze,6);
                    f.Rod(P(.387,1.519,0),P(.418,1.356,.092),.12,.088,Brass,6);
                    f.Rod(P(.418,1.356,.092),P(.327,1.338,.254),.088,0,0xffdfa2,6);
                    for(int i=0;i<3;i++) f.Box(P(.037+i*.046,1.237+i*.006,.306-i*.022),.035,.143-i*.015,.037,bright,.009);
                    break;
                case 3:
                    f.Rod(P(.21,1.483,.083),P(.385,1.692,.016),.083,.041,trim);
                    f.Rod(P(.385,1.692,.016),P(.365,1.865,-.041),.042,0,Light);
                    f.Leaf(P(.223,1.325,.202),P(.397,1.55,.109),.04,.035,trim,Bronze);
                    break;
                case 4:
                    for(int i=0;i<4;i++) f.Leaf(P(.242,1.332+i*.037,.094),P(.425+.021*i,1.383+i*.128,-.123),.065,.055,i%2==0?trim:bright,mid);
                    break;
                case 5:
                    for(int i=0;i<4;i++) f.Leaf(P(.25-i*.048,1.435+i*.031,.149+i*.038),P(.397-i*.076,1.592+i*.085,.085),.061,.041,i%2==0?trim:bright,mid);
                    f.Leaf(P(.205,1.378,.213),P(.34,1.077,.128),.072,.028,cloth,dark);
                    break;
            }
        }
        f.Leaf(V(0,1.393,.315),V(0,1.695,.12),.07,.063,trim,Bronze);
        f.Gem(V(0,1.502,.317),.046,.069,eye);
        if(style==3 || style==4)
        {
            f.Rod(V(0,1.624,0),V(0,1.743,-.034),.078,.069,Brass);
            var path=new[]{V(0,1.714,0),V(0,1.845,-.064),V(0,1.866,-.22),V(0,1.752,-.39),V(0,1.48,-.426)};
            for(int i=0;i<4;i++)f.Rod(path[i],path[i+1],.103,.097-i*.025,cloth);
        }
        if(style==0 || style==1 || style==4)
            f.Leaf(V(0,1.55,.256),V(0,style==1?1.958:1.8,.005),.083,.06,bright,trim);
    }
}
