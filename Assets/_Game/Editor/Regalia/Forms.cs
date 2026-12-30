using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static System.Math;

// Shared faceted geometry for the miniature figures and their architecture.
// In model space +Y is up and +Z faces the player. Pigments are sRGB.
public static partial class Regalia
{
    const int Ink=0x172139, Leather=0x603a35, Bronze=0xb36a36, Brass=0xffbf54, Light=0xffe8a2,
        Bone=0xffedc4, Steel=0x799bb7, Silver=0xd0e4ee, Shade=0x344564, Void=0x0a1224;
    const double Tau=2*PI;
    static Vector3 V(double x, double y, double z) => new Vector3((float)x,(float)y,(float)z);
    static Color32 Paint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,
        rgb>0xffffff ? (byte)0 : rgb==Brass || rgb==Light || rgb==Silver || rgb==Steel ? (byte)255 : (byte)45);
    static int Lit(int rgb) => rgb | 0x1000000;

    sealed class Form
    {
        readonly List<Vector3> verts=new List<Vector3>();
        readonly List<Color32> paint=new List<Color32>();
        readonly List<int> triangles=new List<int>();
        readonly List<BoneWeight> weights=new List<BoneWeight>();
        public readonly List<Transform> bones=new List<Transform>();
        int joint;
        public void Bind(Transform bone)
        {
            if(!bones.Contains(bone)) bones.Add(bone);
            joint=bones.IndexOf(bone);
        }
        public void Face(int color, params Vector3[] points)
        {
            int first=verts.Count;
            foreach(var p in points)
            {
                verts.Add(p);
                paint.Add(Paint(color));
                if(bones.Count>0) weights.Add(new BoneWeight{boneIndex0=joint, weight0=1});
            }
            for(int i=2;i<points.Length;i++)
            {
                triangles.Add(first); triangles.Add(first+i-1); triangles.Add(first+i);
            }
        }
        void Bridge(Vector3[] a, Vector3[] b,int color)
        {
            for(int i=0;i<a.Length;i++)
            {
                int j=(i+1)%a.Length;
                Face(color,a[i],a[j],b[j],b[i]);
            }
        }
        public void Box(Vector3 p,double w,double h,double d,int c,double bevel=0)
        {
            double a=w/2,b=h/2,f=d/2,r=Min(bevel,Min(a,Min(b,f))*.85);
            Vector3[] Ring(double y,double s) => new[]{p+V(-a+s,y,f-s),p+V(a-s,y,f-s),p+V(a-s,y,-f+s),p+V(-a+s,y,-f+s)};
            var lo=Ring(-b+r,0);var hi=Ring(b-r,0);
            Bridge(lo,hi,c);
            if(r>0)
            {
                var lower=Ring(-b,r);var upper=Ring(b,r);
                Bridge(lower,lo,c);Bridge(hi,upper,c);lo=lower;hi=upper;
            }
            Array.Reverse(lo); Face(c,lo);Face(c,hi);
        }
        // Radius, depth and centre shift can change independently at each course.
        public void Turn(double x,double z,int sides, params (double y,double rx,double rz,double dz,int c)[] courses)
        {
            Vector3[] prev=null;
            foreach(var row in courses)
            {
                var ring=new Vector3[sides];
                for(int i=0;i<sides;i++)
                {
                    double angle=Tau*i/sides;
                    ring[i]=V(x+row.rx*Sin(angle),row.y,z+row.dz+row.rz*Cos(angle));
                }
                if(prev!=null) Bridge(prev,ring,row.c);
                else Face(row.c,ring.Reverse().ToArray());
                prev=ring;
            }
            Face(courses.Last().c,prev);
        }
        public void Rod(Vector3 start,Vector3 end,double r,double tip,int c,int n=8)
        {
            var axis=(end-start).normalized;
            var u=Vector3.Cross(axis,Abs(axis.z)<0.9 ? Vector3.forward:Vector3.right).normalized;
            var v=Vector3.Cross(axis,u);
            var lo=new Vector3[n];var hi=new Vector3[n];
            for(int i=0;i<n;i++)
            {
                double a=Tau*i/n;
                var dir=u*(float)Cos(a)+v*(float)Sin(a);
                lo[i]=start+dir*(float)r;hi[i]=end+dir*(float)Max(.0001,tip);
            }
            Bridge(lo,hi,c);Array.Reverse(lo);Face(c,lo);Face(c,hi);
        }
        public void Orb(Vector3 p,double x,double y,double z,int c,int sides=10)
        {
            Turn(p.x,p.z,sides,(p.y-y,.2*x,.2*z,0,c),(p.y-.73*y,.74*x,.74*z,0,c),
                (p.y-.18*y,x,z,0,c),(p.y+.42*y,.92*x,.92*z,0,c),(p.y+.83*y,.58*x,.58*z,0,c),(p.y+y,.13*x,.13*z,0,c));
        }
        // A raised central arris gives each blade or feather two distinct planes.
        public void Leaf(Vector3 basePoint,Vector3 tip,double width,double relief,int c,int shade)
        {
            Vector3 axis=tip-basePoint;
            Vector3 middle=basePoint+axis*.42f;
            Vector3 side=new Vector3(axis.y,-axis.x,0).normalized*(float)width;
            var ridge=middle+Vector3.forward*(float)relief;
            Face(c,basePoint,middle-side,ridge); Face(c,ridge,middle-side,tip);
            Face(shade,basePoint,ridge,middle+side);Face(shade,middle+side,ridge,tip);
            Face(shade,basePoint,middle+side,tip,middle-side);
        }
        public void Gem(Vector3 at,double w,double h,int c)
        {
            Leaf(at-Vector3.up*(float)h,at+Vector3.up*(float)h,w,w*.7,c,Lit(c));
        }
        public Mesh Bake(string name, Transform root=null)
        {
            string path=Art+"/"+name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create=!mesh;
            if(create)mesh=new Mesh {name=name};
            else mesh.Clear(false);
            mesh.SetVertices(verts);mesh.SetColors(paint);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            if(root!=null)
            {
                mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*root.localToWorldMatrix).ToArray();
                mesh.boneWeights=weights.ToArray();
            }
            if(create)AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
