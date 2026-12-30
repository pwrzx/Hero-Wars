using UnityEngine;
using static System.Math;

public static partial class Regalia
{
    static Form Armory(string id)
    {
        var f=new Form();
        if(id.StartsWith("armor."))
        {
            int rank=id=="armor.oak"?0:id=="armor.sentinel"?1:2;
            int rim=rank==0?Bronze:rank==1?Silver:Brass;
            int ground=rank==0?0x99482b:rank==1?0x155089:0x751f42;
            int jewel=rank==0?0x92e154:rank==1?0x55ffff:0xff6544;
            if(rank==0)
            {
                f.Rod(V(0,0,-.057),V(0,0,.061),.49,.49,rim,14);
                f.Rod(V(0,0,.06),V(0,0,.079),.426,.42,ground,14);
                for(int i=-2;i<=2;i++) f.Box(V(i*.153,0,.079),.012,2*Sqrt(.16-Pow(i*.153,2)),.008,Leather);
            }
            else
            {
                // Nested kite outlines with a proud central boss.
                for(int layer=0;layer<2;layer++)
                {
                    double s=layer==0?1:.81,z=layer==0?.043:.084;
                    var outline=new[]{V(0,.5,0),V(.422,.342,0),V(.348,-.183,0),V(0,-.52,0),V(-.348,-.183,0),V(-.422,.342,0)};
                    for(int i=0;i<outline.Length;i++)
                    {
                        Vector3 a=outline[i]*(float)s,b=outline[(i+1)%6]*(float)s;
                        f.Face(layer==0?rim:ground,a+V(0,0,z),b+V(0,0,z),V(0,0,z+.037));
                        f.Face(layer==0?Bronze:Ink,a+V(0,0,z),b+V(0,0,z),b-V(0,0,.055),a-V(0,0,.055));
                        f.Face(Ink,a-V(0,0,.055),b-V(0,0,.055),V(0,0,-.056));
                    }
                }
            }
            foreach(int d in new[]{-1,1})
            {
                f.Leaf(V(0,-.15,.132),V(d*.338,.277,.125),.074,.044,rim,Light);
                if(rank==2)f.Leaf(V(d*.17,.066,.1),V(d*.367,.5,.096),.086,.053,Brass,Light);
                f.Orb(V(d*.32,.283,.089),.027,.027,.028,Light,6);
            }
            f.Leaf(V(0,-.38,.131),V(0,.39,.13),.131,.064,rim,Light);
            f.Gem(V(0,.014,.195),.078,.135,jewel);
            return f;
        }

        int tier=id[id.Length-1]-'1';
        int metal=tier==0?Steel:tier==1?Silver:Brass;
        int inlay=tier==0?0xea6536:tier==1?0x33d1ff:id.Contains("sword")?0xff4635:0xbe69ff;
        int core=tier==0?Shade:tier==1?0x1460a3:0x4a267f;
        bool sword=id.Contains("sword");
        f.Rod(V(0,-.118,0),V(0,sword?.163:.682,0),.031,.039,Leather);
        for(int i=0;i<6;i++)f.Rod(V(0,i*.04-.09,0),V(0,i*.04-.079,0),.036,.036,core);
        f.Orb(V(0,-.121,0),.053,.056,.053,metal,8);
        f.Rod(V(0,.117,0),V(0,.146,0),.053,.053,metal);
        if(sword)
        {
            double w=.075+tier*.016;
            f.Turn(0,0,4,(.149,w*.75,.029,0,metal),(.253,w,.042,0,Silver),
                (.326,w*.79,.038,0,Silver),(.69,w*.63,.033,0,tier==2?Light:Silver),(.853,.001,.001,0,Light));
            foreach(int d in new[]{-1,1})
            {
                f.Rod(V(0,.153,0),V(d*.159,.151+tier*.029,0),.051,.029,metal,6);
                f.Leaf(V(0,.198,d*.041),V(0,.714,d*.031),.023,.008,core,inlay);
                if(tier>0)f.Leaf(V(d*.092,.147,0),V(d*.184,.197+tier*.06,0),.036,.04,metal,Light);
            }
        }
        else if(id.Contains("axe"))
        {
            f.Rod(V(0,.481,0),V(0,.768,0),.066,.05,metal);
            foreach(int d in new[]{-1,1})
            {
                if(d<0 && tier==0){f.Box(V(-.068,.615,0),.119,.094,.114,Steel,.014);continue;}
                Vector3 P(double x,double y,double z=0)=>V(x*d,y,z);
                foreach(int side in new[]{-1,1})
                {
                    var a=P(0,.527,.045*side);var b=P(0,.678,.045*side);
                    var mid=P(.158,.606,.056*side);
                    var edge=new[]{P(.174,.817),P(.261,.673),P(.262,.53),P(.162,.382-tier*.043)};
                    f.Face(core,a,b,mid);
                    f.Face(metal,b,edge[0],mid);f.Face(metal,mid,edge[3],a);
                    for(int i=0;i<3;i++)f.Face(i==1?Silver:metal,mid,edge[i],edge[i+1]);
                    f.Face(Shade,a,edge[3],P(0,.527));f.Face(Shade,b,edge[0],P(0,.678));
                }
            }
        }
        else
        {
            f.Turn(0,0,8,(.426,.049,.049,0,metal),(.536,.114,.114,0,core),
                (.682,.132,.132,0,metal),(.761,.057,.057,0,Light),(.84,.001,.001,0,metal));
            for(int i=0;i<6+tier*2;i++)
            {
                Vector3 r=V(Cos(Tau*i/(6+tier*2)),0,Sin(Tau*i/(6+tier*2)));
                f.Rod(V(0,.56,0)+r*.089f,V(0,.66,0)+r*(.184f+tier*.022f),.072,tier==0?.056:.002,metal,5);
            }
        }
        f.Orb(V(0,sword?.164:.61,0),.072,.081,.072,metal,8);
        f.Gem(V(0,sword?.164:.61,sword?.07:.125),.043,.069,inlay);
        return f;
    }

    static Form Coffer(int tier)
    {
        var f=new Form();
        int wood=new[]{0x93452a,0x2064a4,0x793bb2,0xc52f3a}[tier];
        int edge=tier==0?Bronze:tier==1?Silver:Brass;
        int gem=new[]{0xffd47b,0x39ffff,0xed87ff,0xffe76a}[tier];
        f.Box(V(0,.25,0),1.144,.476,.729,wood,.044);
        f.Box(V(0,.064,0),1.18,.109,.784,edge,.02);
        f.Box(V(0,.458,0),1.2,.067,.784,Ink,.015);
        f.Rod(V(-.57,.466,0),V(.57,.466,0),.362,.362,wood,12);
        foreach(int d in new[]{-1,1})
        {
            f.Box(V(d*.424,.271,0),.126,.42,.771,edge,.02);
            f.Rod(V(d*.36,.468,0),V(d*.49,.468,0),.393,.393,edge,12);
            foreach(double h in new[]{.16,.36,.565}) f.Orb(V(d*.424,h,.389),.028,.028,.017,Light,6);
            if(tier>1)f.Leaf(V(d*.103,.354,.412),V(d*.578,.642,.389),.077,.054,edge,Light);
            if(tier==3)f.Rod(V(d*.41,.818,0),V(d*.5,.985,0),.073,0,Brass);
        }
        f.Box(V(0,.498,0),1.2,.074,.797,edge,.015);
        f.Box(V(0,.403,.418),.266,.285,.096,edge,.036);
        f.Gem(V(0,.412,.474),.087,.126,gem);
        if(tier==3)f.Gem(V(0,.845,.021),.119,.213,gem);
        return f;
    }
}
