using UnityEngine;
using static System.Math;

public static partial class Regalia
{
    // Shadow stone, dressed stone, face, roof tiles, banner, stained glass.
    static readonly int[][] Keeps={
        new[]{0x273549,0x49576a,0x83929a,0x175950,0x329465,0xffbf5e},
        new[]{0x352639,0x614453,0xa37565,0x7b302f,0xc04328,0xff773a},
        new[]{0x1c3658,0x435f85,0x85afd1,0x255298,0x39a1cc,0x91faff},
        new[]{0x1c2643,0x384569,0x737ba0,0x253463,0x128489,0x4dffe8}
    };

    static void Citadel(int chapter)
    {
        var p=Keeps[chapter];
        int dark=p[0],stone=p[1],ash=p[2],roof=p[3],silk=p[4],glow=Lit(p[5]);
        var room=new Form();var baseWall=new Form();var cap=new Form();var deck=new Form();
        void Cornice(Form f,double y)
        {
            f.Box(V(0,y-.067,0),2.58,.142,1.55,dark,.031);
            f.Box(V(0,y+.01,0),2.64,.064,1.61,Bronze,.016);
            for(int i=-2;i<=2;i++)f.Box(V(i*.518,y+.072,0),.509,.095,1.61,ash,.018);
        }
        Cornice(room,0);Cornice(deck,0);Cornice(cap,0);
        room.Turn(.12,.121,12,(.12,.479,.237,0,Ink),(.122,.437,.18,0,Ink));
        room.Box(V(0,.83,-.694),2.34,1.6,.13,Void);
        // A recessed fan of voussoirs frames the occupied floor.
        for(int i=0;i<11;i++)
        {
            Vector3 Arc(int j,double r)=>V(Cos(PI*j/11)*r,.72+Sin(PI*j/11)*r*.72,-.579);
            room.Face(i%2==0?dark:stone,Arc(i,.924),Arc(i,1.22),Arc(i+1,1.22),Arc(i+1,.924));
        }
        for(int i=-2;i<=2;i++)room.Box(V(.33*i,.752,-.615),.046,1.321,.052,Ink);
        foreach(int d in new[]{-1,1})
        {
            double x=d*1.117;
            room.Box(V(x,.804,0),.22,1.47,1.283,stone,.028);
            room.Box(V(x,.861,.664),.119,1.24,.077,ash,.021);
            foreach(double y in new[]{.207,1.445})
            {
                room.Box(V(x,y,0),.359,.176,1.51,ash,.032);
                room.Box(V(x,y+(y<.5?.095:-.095),0),.297,.048,1.446,Bronze,.009);
            }
            room.Box(V(x,.909,.717),.192,.33,.118,roof,.037);
            room.Gem(V(x,.905,.79),.081,.147,Brass);
            room.Gem(V(x,.906,.836),.043,.092,glow);
            deck.Box(V(x,.254,-.165),.298,.316,1.17,stone,.04);
            deck.Box(V(x,.421,-.165),.358,.094,1.268,Brass,.025);
            deck.Rod(V(x,.462,-.464),V(x,.728,-.464),.123,.079,roof);
            deck.Gem(V(x,.779,-.364),.108,.197,glow);
            for(int i=0;i<15;i++)
                baseWall.Box(V(d*1.04,-.37-i*.6,.071),i%2==0?.338:.407,.589,1.356,i%2==0?stone:dark,.026);
        }
        baseWall.Box(V(0,-4.54,-.056),2.27,9,1.321,dark);
        for(int row=0;row<18;row++)
        {
            int count=row%2+3;
            double width=1.84/count;
            for(int i=0;i<count;i++)
                baseWall.Box(V(-.92+width*(i+.5),-.33-.497*row,.602),width-.011,.482,.088,(i+row)%4==0?stone:dark,.014);
        }
        for(int i=0;i<3;i++)
        {
            double y=-3.1-2.48*i;
            foreach(int d in new[]{-1,0,1})
            {
                double x=d*.5;
                baseWall.Box(V(x,y,.659),.274,.82,.039,Void,.019);
                baseWall.Box(V(x,y,.689),.087,.599,.021,glow);
                baseWall.Gem(V(x,y+.299,.709),.061,.117,glow);
                baseWall.Box(V(x,y-.426,.7),.354,.095,.209,stone,.017);
            }
        }
        baseWall.Box(V(0,-.812,.715),1.02,1.431,.068,roof);
        baseWall.Face(roof,V(-.51,-1.526,.747),V(.51,-1.526,.747),V(0,-2.058,.747));
        for(int d=-1;d<=1;d+=2)
        {
            baseWall.Box(V(d*.407,-.812,.755),.043,1.412,.015,Brass);
            baseWall.Rod(V(d*.407,-1.51,.757),V(0,-1.925,.757),.021,.021,Brass,5);
            baseWall.Leaf(V(0,-1.195,.782),V(d*.332,-.546,.787),.101,.029,silk,Brass);
        }
        baseWall.Gem(V(0,-.976,.821),.144,.401,Brass);
        baseWall.Gem(V(0,-.955,.927),.072,.177,glow);

        for(int i=-2;i<=2;i++)
            cap.Box(V(i*.513,.236,.574),.317,.313,.378,ash,.035);
        int facets=chapter==1?4:chapter==2?6:8;
        double height=new[]{.77,.59,1.02,.892}[chapter];
        for(int i=0;i<3;i++)
        {
            double r=1.214-i*.371, y=.199+height*i/3;
            cap.Turn(0,-.098,facets,(y,r,.783*r,0,dark),(y+.046,r,.783*r,0,i==0?Bronze:silk),
                (y+.051+height/3,r-.401,.783*(r-.401),0,roof));
        }
        double peak=.258+height;
        cap.Rod(V(0,peak-.157,0),V(0,peak+.369,0),.044,.025,Brass);
        cap.Orb(V(0,peak+.363,0),.067,.069,.067,Brass);
        cap.Face(silk,V(0,peak+.313,0),V(-.59,peak+.326,0),V(-.421,peak+.194,0),V(0,peak+.062,0));
        cap.Face(silk,V(0,peak+.062,0),V(-.421,peak+.194,0),V(-.584,peak+.048,0));
        cap.Gem(V(0,.279,.793),.152,.216,Brass);
        cap.Gem(V(0,.284,.884),.075,.126,glow);
        Solid(room,"TowerRoom"+chapter,World);
        Solid(cap,"TowerCrown"+chapter,World);
        Solid(baseWall,"TowerFoundation"+chapter,World);
        Solid(deck,"HeroBalcony"+chapter,World);
    }

    static Form Podium()
    {
        var f=new Form();
        f.Turn(0,0,16,(-.305,1.194,1.194,0,Ink),(-.233,1.194,1.194,0,Shade),
            (-.205,1.155,1.155,0,Bronze),(-.098,1.122,1.122,0,Ink),(-.074,1.17,1.17,0,Brass),
            (-.033,1.17,1.17,0,Bronze),(-.009,1.128,1.128,0,Light),(0,1.062,1.062,0,Shade));
        f.Turn(0,0,20,(.001,.824,.609,0,0x26344b),(.004,.73,.508,0,0x172336));
        for(int i=0;i<16;i++)
        {
            double a=i*Tau/16;
            f.Orb(V(Sin(a)*1.138,-.149,Cos(a)*1.138),.041,.051,.041,Brass,6);
        }
        return f;
    }
}
