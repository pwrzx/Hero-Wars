using UnityEngine;

public static partial class Regalia
{
    static void Guard(int rank)
    {
        string name="Goblin"+rank;
        var root=new GameObject(name);
        void Part(Form f,string part,double x=0)
        {
            var node=new GameObject(part);
            node.transform.SetParent(root.transform,false);
            node.transform.localPosition=V(x,0,0);
            Attach(node,f,name+" "+part);
        }
        int flesh=new[]{0x86b844,Bone,0xc94742}[rank];
        int cloth=new[]{0xc5422b,0x794fb2,0x781f3e}[rank];
        int plate=new[]{Leather,0x434969,0x392538}[rank];
        int trim=rank==1?Steel:Brass;
        double size=1+.093*rank;
        var body=new Form();var arm=new Form();var face=new Form();
        body.Turn(0,0,9,(.296,.258,.183,0,cloth),(.43,.208,.164,0,cloth),(.53,.23,.174,0,Leather),
            (.788,.294*size,.203,0,plate),(.877,.254,.158,0,trim),(.972,.126,.115,0,cloth));
        body.Box(V(0,.485,.185),.125,.103,.06,trim,.018);
        body.Leaf(V(-.205,.558,.124),V(.211,.863,.129),.063,.116,cloth,cloth);
        foreach(int d in new[]{-1,1})
        {
            var leg=new Form();
            leg.Rod(V(0,.108,0),V(0,.456,0),.097,.124,plate);
            leg.Box(V(0,.084,.059),.23,.174,.316,Leather,.048);
            leg.Rod(V(0,.149,0),V(0,.214,0),.118,.121,trim);
            Part(leg,d<0?"Goblin leg":"Goblin leg.001",d*.155);
            var a=d<0?arm:body;
            Vector3 P(double x,double y,double z)=>V(x*d,y,z);
            a.Rod(P(.225,.813,0),P(.402,.612,.124),.116,.099,flesh);
            a.Orb(P(.315,.823,.035),.14*size,.132*size,.178,plate,8);
            a.Rod(P(.365,.682,.093),P(.419,.589,.145),.114,.109,trim);
            a.Orb(P(.427,.55,.167),.112,.122,.116,flesh,8);
            if(rank==2)a.Rod(P(.372,.861,.026),P(.525,1.036,.037),.081,.001,Bone,5);
            face.Orb(P(.133,1.112,.243),.109,.096,.053,Void,8);
            face.Leaf(P(.061,1.087,.296),P(.22,1.142,.271),.037,.012,Lit(rank==1?0x66ffff:0xffda44),Lit(0xff9b27));
            face.Rod(P(.034,1.135,.299),P(.253,1.215,.209),.042,.061,rank==0?0x527623:plate,6);
            if(rank==0)
            {
                face.Leaf(P(.185,1.107,.035),P(.582,1.329,-.064),.136,.086,flesh,0x527623);
                face.Leaf(P(.274,1.119,.096),P(.515,1.286,-.017),.059,.021,0xba6851,0xef9467);
                face.Orb(P(.371,1.097,.072),.034,.055,.029,Brass);
            }
            else
            {
                face.Rod(P(.238,1.249,.024),P(.413,1.305,.052),.109,.067,trim);
                face.Rod(P(.413,1.305,.052),P(rank==2?.491:.366,rank==2?1.562:1.439,.042),.071,0,Bone);
            }
            face.Rod(P(.145,.948,.252),P(.169,1.056,.286),.039,0,Bone,5);
        }
        face.Orb(V(0,1.132,.021),.337*size,.289,.266,flesh,12);
        face.Box(V(0,.976,.129),.393,.179,.241,flesh,.049);
        face.Box(V(0,.979,.254),.297,.037,.014,Void);
        face.Orb(V(0,1.045,.262),.069,.054,.067,rank==1?Ink:flesh,6);
        if(rank==1)for(int i=-2;i<=2;i++)face.Box(V(i*.047,.982,.266),.033,.051,.021,Bone,.005);
        face.Turn(0,0,12,(1.197,.354*size,.273,0,plate),(1.252,.36*size,.288,0,trim),
            (1.375,.302,.244,-.043,rank==0?cloth:plate),(1.459,.116,.108,-.063,rank==0?cloth:plate));
        if(rank==0)face.Leaf(V(0,1.393,-.06),V(.228,1.55,-.124),.106,.067,cloth,0xf28129);
        else face.Gem(V(0,1.285,.288),.067,.147,rank==1?0x92ffff:0xff4834);
        arm.Rod(V(-.293,.342,.186),V(-.786,.925,.231),.036,.046,Leather);
        if(rank==0)
        {
            arm.Rod(V(-.724,.616,.226),V(-.507,.793,.226),.027,.044,Brass);
            arm.Leaf(V(-.587,.671,.227),V(-.955,1.138,.269),.109,.055,Silver,Steel);
        }
        else if(rank==1)
        {
            arm.Box(V(-.788,.932,.235),.332,.214,.185,Steel,.033);
            arm.Gem(V(-.792,.929,.336),.07,.106,0x73ffff);
        }
        else
        {
            arm.Orb(V(-.795,.963,.27),.161,.17,.143,plate,8);
            for(int i=0;i<6;i++)arm.Rod(V(-.795,.963,.27),V(-.795+.243*System.Math.Cos(i*Tau/6),.963+.241*System.Math.Sin(i*Tau/6),.283),.081,0,Brass,5);
        }
        Part(body,"Tunic");Part(face,"Goblin head");Part(arm,"Club handle");
        Save(root,World);
        UnityEngine.Object.DestroyImmediate(root);
    }
}
