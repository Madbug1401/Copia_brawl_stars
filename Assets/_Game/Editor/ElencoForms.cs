using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FPSLAN;
using Ring=FPSLAN.OrganicMesh.Ring;

// Escultura local em coordenadas de cada pose. Cada curva de dedo passa
// pelo metacarpo, pelas duas articulaÃ§Ãµes visÃ­veis e pela polpa. A topologia
// mantÃ©m-se entre as expressÃµes para se poder animar a abertura dos dedos.
public sealed class ElencoForms
{
    readonly OrganicMesh mesh=new OrganicMesh();
    readonly Color skin, nail;
    readonly float release;
    readonly Vector3 wrist;
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z)*.001f;
    static Color Tone(string code) {ColorUtility.TryParseHtmlString("#"+code,out Color c);return c;}
    static Color Shade(Color c,float k)=>new Color(c.r*k,c.g*k,c.b*k,1f);
    static Ring R(Vector3 v,float rx,float ry,Color c)=>new Ring(v,rx*.001f,ry*.001f,c);
    static Vector3 Mid(Vector3 a,Vector3 b,float t)=>Vector3.LerpUnclamped(a,b,t);
    static Vector3 Project(Vector3 v,Vector3 normal){
        var d=Vector3.ProjectOnPlane(v,normal);
        if(d.sqrMagnitude<.00001f)d=Vector3.ProjectOnPlane(Vector3.up,normal);
        return d.normalized;
    }
    ElencoForms(Color tone,float t,Vector3 w){
        skin=tone;nail=Color.Lerp(tone,Tone("DEA285"),.26f);
        release=t;wrist=w;
    }
    void Pad(Vector3 c,Vector3 along,Vector3 normal,float a,float b,float d,Color col)
    {
        mesh.Ellipsoid(c,Quaternion.LookRotation(along,Project(normal,along)),P(a,b,d),col,12);
    }
    void Palm(Vector3 width,Vector3 mid,Vector3 knuckles,float w0=33f,float w=50f,float h=20f)
    {
        var dir=(mid-wrist).normalized;
        var rolls=new[]{R(wrist-dir*.018f,w0*.89f,h*.87f,Shade(skin,.91f)),
            R(wrist,w0,h,skin),R(mid,w*.89f,h*1.09f,skin),
            R(Mid(mid,knuckles,.64f),w,h,skin),R(knuckles,w*.955f,h*.8f,skin)};
        mesh.Tube(OrganicMesh.Smooth(rolls,3),width,true,true,16,3,.53f);
    }
    void Digit(Vector3 width,Vector3 normal,Vector3 k,Vector3 a,Vector3 b,Vector3 tip,float size,bool thumb=false)
    {
        var pale=Shade(skin,1.055f);
        var crease=Shade(skin,.86f);
        var points=new[]{
            R(k,size*1.16f,size*1.14f,skin),
            R(Mid(k,a,.50f),size*1.02f,size,skin),
            R(Mid(k,a,.87f),size*1.03f,size*.98f,skin),
            R(a,size*1.045f,size*1.02f,pale),
            R(Mid(a,b,.20f),size*.945f,size*.925f,crease),
            R(Mid(a,b,.57f),size*.94f,size*.92f,skin),
            R(b,size*.957f,size*.925f,skin),
            R(Mid(b,tip,.18f),size*.882f,size*.86f,crease),
            R(Mid(b,tip,.7f),size*.87f,size*.84f,skin),
            R(tip,size*.805f,size*.773f,skin)};
        mesh.Tube(OrganicMesh.Smooth(points,2),width,true,true,10,3,.76f);
        var tangent=(tip-b).normalized;
        var n=Project(normal,tangent);
        Pad(tip+n*(size*.000765f)-tangent*(size*.000315f),tangent,n,
            size*.586f,size*.13f,size*(thumb?.75f:.66f),nail);
    }
    void Thumb(Vector3 palm,Vector3 a,Vector3 b,Vector3 c,Vector3 normal,float size=14f)
    {
        var tangent=a-palm;
        var across=Vector3.Cross(tangent.normalized,normal).normalized;
        if(across.sqrMagnitude<.01f)across=Vector3.up;
        Pad(Mid(palm,a,.21f),tangent,across,18,20,30,skin);
        Digit(across,normal,palm,a,b,c,size,true);
    }
    // Escultura exclusiva da cÃ¢mara FP. A pose de corpo inteiro permanece intacta.
    public static Mesh LincePalm(float spread=0)
    {
        var form=new ElencoForms(Tone("673824"),0,ElencoHands.Anchor("sniper",false));
        form.Palm(Vector3.up,P(57,-35,-41),P(53,-28,5),36,49,21);
        form.Digit(Vector3.up,Vector3.right,P(52,5,1),P(55,10,39),P(45,11,65),P(26,9,76),12.6f);
        for(int f=0;f<3;f++){
            float y=-19-23*f,z=-f*9;
            form.Digit(Vector3.up,Vector3.forward,P(52,y,z),P(32,y+1,42+z),
                P(-18,y+2,46+z),P(-43-spread+f*2,y+3,21+z),f==2?10.8f:12.6f);
        }
        form.Thumb(P(49,-39,-61),P(9,-61,-80),P(-49-spread,-42,-72),
            P(-60-spread,2,-34),new Vector3(-1,.2f,-.3f),17);
        form.Pad(P(-32,-55,-75),P(-61,17,10),Vector3.down,21,16,42,form.skin);
        return form.mesh.ToMesh("sniper_FPHandR");
    }
    [MenuItem("FPS-LAN/Elenco/Esculpir mÃ£o direita FP do Lince")]
    public static void BakeLincePalm()
    {
        Save(LincePalm(),"Assets/_Game/Characters/Lince/Resources/Characters/sniper_FPHandR.asset");
        AssetDatabase.SaveAssets();
    }
    public static void ReviewLincePalm(){BakeLincePalm();ElencoReview.Run();}
    // As duas vistas usam a mesma anatomia. A manga da vista prÃ³xima
    // continua no mesmo renderer para acompanhar o pulso durante a recarga.
    Mesh SpraySleeve(bool left)
    {
        Vector3 Q(float x,float y,float z)=>P(left?-x:x,y,z);
        Vector3 axis=Q(125,-300,-164).normalized;
        var transverse=Q(1,.32f,0).normalized;
        void Loft(Vector3 across,params Ring[] r)=>mesh.Tube(OrganicMesh.Smooth(r,4),across,true,true,20,4,.56f);

        // Manga assimÃ©trica com bainha, pregas e costura dupla.
        var cloth=Tone("385492");var edge=Tone("7193D2");var lining=Tone("172540");
        var top=Vector3.ProjectOnPlane(Q(-.35f,.34f,-1),axis).normalized;
        Ring Fold(float d,float a,float b,Color col,float shift=0)=>
            R(wrist+axis*d*.001f+transverse*shift*.001f,a,b,col);
        Loft(transverse,Fold(-7,37,34,lining),Fold(-6,44,41,edge),Fold(-3,46,43,edge),
            Fold(2,46,43,cloth),Fold(30,48,45,cloth),Fold(33,49,46,edge),
            Fold(36,48,45,lining),Fold(40,51,47,cloth),Fold(53,62,56,cloth,3),
            Fold(68,63,58,cloth,5),Fold(83,59,54,cloth,2),Fold(96,62,60,cloth,-2),
            Fold(119,68,66,cloth,-4),Fold(158,67,65,cloth,0),Fold(192,76,69,cloth,4),
            Fold(230,73,70,cloth),Fold(390,79,74,cloth));
        var button=wrist+axis*.015f+top*.044f;
        mesh.Ellipsoid(button,Quaternion.LookRotation(axis,top),P(8,3,8),Tone("E9AF45"),18);
        mesh.Ellipsoid(button+top*.003f,Quaternion.LookRotation(axis,top),P(4,1,4),Tone("986127"),14);
        return mesh.ToMesh("Manga");
    }

    static Mesh SprayHand(bool view, bool left)
    {
        var skin = Tone("683728");
        var hand = MrSHand.Create(view, left, skin, false);
        var down = MrSHand.Create(view, left, skin, true);
        var rest = hand.vertices;
        var normal = hand.normals;
        var delta = down.vertices;
        var dn = down.normals;
        UnityEngine.Object.DestroyImmediate(down);
        if (delta.Length != rest.Length) throw new InvalidOperationException("Topologia do indicador do Mr.S");
        for (int i = 0; i < rest.Length; i++)
        {
            delta[i] -= rest[i];
            dn[i] -= normal[i];
        }
        if (view)
        {
            var sleeve = new ElencoForms(default, 0, ViewModelRig.SprayViewWrist(left)).SpraySleeve(left);
            var combined = new Mesh();
            combined.CombineMeshes(new[]{new CombineInstance{mesh=hand},new CombineInstance{mesh=sleeve}},true,false);
            UnityEngine.Object.DestroyImmediate(sleeve);
            UnityEngine.Object.DestroyImmediate(hand);
            hand = combined;
            Array.Resize(ref delta,hand.vertexCount);
            Array.Resize(ref dn,hand.vertexCount);
        }
        hand.name = "sprayer_" + (view ? "View" : "Hand") + (left ? "L" : "R");
        hand.RecalculateBounds();
        hand.AddBlendShapeFrame("Pressionar",100,delta,dn,null);
        return hand;
    }

    [MenuItem("FPS-LAN/Elenco/Mr.S/Recriar mÃ£os nas duas perspetivas")]
    public static void BakeSprayHands()
    {
        const string dir = "Assets/_Game/Characters/MrS/Resources/Characters/";
        foreach (bool view in new[]{false,true})
        foreach (bool left in new[]{false,true})
        {
            var hand = SprayHand(view,left);
            Save(hand,dir+hand.name+".asset");
        }
        AssetDatabase.SaveAssets();
    }

    public static void BakeSprayView() => BakeSprayHands();
    public static void SprayViewReview(){BakeSprayHands();ElencoReview.Run();}
    static void SprayModels()
    {
        const string dir="Assets/_Game/Characters/MrS/Resources/Characters/";
        var can=new OrganicMesh();
        var denim=Tone("415B98");var ink=Tone("182746");var sky=Tone("8DAADE");
        var gold=Tone("FFBE32");var red=Tone("E83350");var paper=Tone("FFF6DD");
        var silver=Tone("C7D5E5");var teal=Tone("11BCA7");
        void Lathe(params (float y,float r,Color c)[] profile)
        {
            can.Tube(profile.Select(t=>R(P(0,t.y,0),t.r,t.r,t.c)).ToArray(),Vector3.right,true,true,40,2,.025f);
        }
        Lathe((-112,42,ink),(-110,47,silver),(-107,47,silver),(-105,45,ink),(-102,46,teal),
              (-92,46,teal),(-89,46,gold),(-85,46,gold),(-84,46,paper),(32,46,paper),
              (34,46,red),(47,46,red),(48,46,ink),(51,47,silver),(54,47,silver),
              (55,44,ink),(58,43,silver),(68,36,silver),(75,24,paper),(76,20,ink),(79,20,ink));
        Lathe((78,14,ink),(81,15,gold),(97,15,gold),(100,12,gold));
        // Um Ãºnico orifÃ­cio frontal em +Z. A face de trÃ¡s Ã© lisa.
        can.Tube(new[]{R(P(0,90,12),7,7,ink),R(P(0,90,16),7,7,ink),R(P(0,90,17),4,4,Tone("090E1D"))},Vector3.up,true,true,20,2,.05f);
        for(int i=0;i<11;i++){
            float angle=i*2*Mathf.PI/11;
            var rot=Quaternion.AngleAxis(angle*Mathf.Rad2Deg,Vector3.up);
            float size=4+3*(i%3);
            can.Ellipsoid(rot*P(0,-87+size,45),rot,P(5,size+4,1.8f),teal,14);
        }
        // ImpressÃ£o curva em duas faces, sem outro modelo nem materiais adicionais.
        var paint=can.ToMesh("sprayer_Can");
        var verts=paint.vertices.ToList();var normals=paint.normals.ToList();
        var colors=paint.colors.ToList();var ids=paint.triangles.ToList();
        foreach(float face in new[]{0f,Mathf.PI}){
            void Stamp(float radius,Color color,params (float x,float y,float width)[] rows){
                const int columns=16;
                int start=verts.Count;
                for(int j=0;j<rows.Length;j++){
                    var row=rows[j];
                    for(int i=0;i<=columns;i++){
                        float x=-row.x+row.width*(2f*i/columns-1);
                        float a=face+(x-row.y*.18f)/46f;
                        var n=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                        verts.Add((n*radius+Vector3.up*(row.y-41))*.001f);
                        normals.Add(n);colors.Add(color);
                        if(i>0&&j>0){
                            int t=start+j*(columns+1)+i;
                            ids.AddRange(new[]{t-columns-2,t-columns-1,t,t-columns-2,t,t-1});
                        }
                    }
                }
            }
            Stamp(46.6f,teal,(-12,-35,3),(-3,-19,38),(3,17,39),(12,34,6));
            Stamp(47.1f,ink,(0,-32,3),(0,-24,23),(0,2,33),(0,25,21),(0,31,4));
            Stamp(47.6f,gold,(-8,-24,11),(0,-15,23),(7,-12,15));
            Stamp(48.1f,paper,(-4,-18,15),(0,-11,19),(12,-10,7),(12,-4,7),(0,0,18),(-12,5,7),(-12,10,7),(0,11,19),(4,19,15));
            Stamp(48.3f,red,(22,16,4),(22,24,4));
        }
        paint.SetVertices(verts);paint.SetNormals(normals);paint.SetColors(colors);paint.SetTriangles(ids,0);
        Save(paint,dir+"sprayer_Can.asset");
        var arm=new OrganicMesh();
        Ring Fold(float z,float r,float h,Color color,float dx=0)=>R(P(dx,0,z),r,h,color);
        arm.Tube(OrganicMesh.Smooth(new[]{Fold(-6,40,37,ink),Fold(-4,48,44,sky),Fold(0,50,46,sky),
            Fold(5,50,46,denim),Fold(30,51,47,denim),Fold(34,52,48,sky),Fold(37,50,46,ink),
            Fold(41,51,47,denim),Fold(52,62,56,denim,3),Fold(62,63,59,denim,5),Fold(75,59,56,denim,2),
            Fold(82,59,55,denim,-2),Fold(97,66,62,denim,-4),Fold(122,69,65,denim,-3),Fold(143,64,61,denim,2),
            Fold(153,67,63,denim,4),Fold(163,72,67,denim,6),Fold(184,73,69,denim,4),
            Fold(216,75,71,denim),Fold(239,72,69,denim,-3),Fold(257,76,74,denim),Fold(365,78,74,denim)},3),
            Vector3.right,true,true,28,3,.12f);
        arm.Ellipsoid(P(0,48,17),Quaternion.identity,P(9,4,9),gold,18);
        arm.Ellipsoid(P(0,52,17),Quaternion.identity,P(5,1,5),Tone("B97629"),14);
        Save(arm.ToMesh("sprayer_Denim"),dir+"sprayer_Denim.asset");
    }
    public static void SprayReview()
    {
        ElencoSleeves.Prepare("sprayer");
        SprayModels();
        BakeSprayHands();
        ElencoReview.Run();
    }
    void Lince(bool left)
    {
        if(left)
        {
            // A palma apoia por baixo. O polegar segue a face interior e os dedos
            // sobem em leque, cada um Ã  sua altura.
            Palm(Vector3.forward,P(-38,10,327),P(12,11,337),34,52,21);
            float[] z={373,349,325,302},len={1,1.06f,.98f,.79f};
            for(int f=0;f<4;f++){
                float d=z[f],u=len[f],e=(1.5f-f)*2.1f;
                var k=P(10,12,d);
                var m=Mid(P(50,18,d+e),P(49,3,d+e),release);
                var b=Mid(P(60,26+19*u,d+e),P(74,6,d+e*2),release);
                var tip=Mid(P(55,14+58*u,d+e-2),P(94,9,d+e*3),release);
                Digit(Vector3.forward,Vector3.right,k,m,b,tip,f==3?11.1f:12.5f);
            }
            Thumb(P(-59,16,337),P(-65,38,355),P(-63,60,378),P(-57,78,396),Vector3.left);
        }else{
            Palm(Vector3.up,P(56,-32,-39),P(51,-27,5),34,49,20);
            Digit(Vector3.up,Vector3.right,P(52,5,1),P(55,10,39),P(45,11,65),P(26,9,76),12.6f);
            for(int f=0;f<3;f++){
                float y=-19-23*f,d=-f*7;
                Digit(Vector3.up,Vector3.forward,P(52,y,d),P(35,y+1,32+d),P(3,y+1,37+d),P(-20+f*3,y,22+d),f==2?10.8f:12.6f);
            }
            Thumb(P(47,-34,-56),P(15,-56,-74),P(-27,-54,-72),P(-55,-19,-52),new Vector3(-1,.2f,-.3f),15);
        }
    }
    // O FBX do Lupus nÃ£o tem as cadeias completas dos dedos. As duas
    // expressÃµes partilham os mesmos vÃ©rtices, com aberturas por falange.
    void Lupus(bool left)
    {
        float s=left?-1:1;
        Vector3 A(float x,float y,float z)=>P(s*x,y,z);
        Palm(Vector3.up,A(56,-8,-39),A(59,-9,12),35,48,21);
        for(int j=0;j<4;j++){
            float y=27-23*j,z=11-3.5f*j;
            float gap=(1.5f-j)*5.2f,reach=j==0?.96f:j==1?1:j==2?.94f:.79f;
            var k=A(57,y,z);
            var a=Mid(A(42,y-1,41-1.5f*j),A(52,y+gap*.7f,z+33*reach),release);
            var b=Mid(A(12,y-2,53-1.6f*j),A(44+j*3,y+gap,z+65*reach),release);
            var tip=Mid(A(-16+j*1.4f,y-3,49-1.6f*j),A(33+8*j,y+gap*1.6f,z+92*reach),release);
            Digit(Vector3.up,new Vector3(-.23f*s,.1f,1f),k,a,b,tip,j==3?10.6f:j==0?12.1f:11.83f);
        }
        Thumb(A(57,2,-55),Mid(A(32,14,-55),A(39,24,-61),release),
            Mid(A(2,23,-55),A(14,42,-62),release),Mid(A(-26,28,-42),A(-5,65,-50),release),Vector3.back,14.5f);
    }
    void Cage(bool left)
    {
        if(left)
        {
            // O centro da pega avança cerca de 15 mm do mindinho ao indicador.
            // A palma assenta atrás do arco e as pontas voltam pela face interior.
            Palm(Vector3.up,P(-34,-9,-42),P(-35,-6,2),34,48,20);
            void Grip(float y,float z,float front,float side,float end,float size)
            {
                var k=P(-32,y,z);
                var a=P(-19,y+1,front-5);
                var b=P(10,y-1,front);
                var tip=P(side,y-5,end);
                Digit(Vector3.up,Vector3.Cross(Vector3.up,b-tip),k,a,b,tip,size);
            }
            Grip(29,10,44,28,16,11.4f);
            Grip(6,4,39,28,9,11.9f);
            Grip(-17,-2,32,27,4,11.2f);
            Grip(-38,-3,32,24,9,9.6f);
            Thumb(P(-35,6,-47),P(-9,16,-32),P(16,25,-23),P(28,32,-6),Vector3.right,13);
            return;
        }
        Palm(Vector3.up,P(65,-15,-45),P(43,-12,-5),35,53,21);
        // Em milÃ­metros, a corda esticada passa por z = |y| * 223.36 / 357.
        // Rodar cada falange sem esticar o dedo quando a corda se solta.
        void Hook(Vector3 k,Vector3 a,Vector3 b,Vector3 tip,float size,float fan,float curl)
        {
            Vector3 Turn(Vector3 bone,float angle)
            {
                var open=Quaternion.Euler(fan,angle,0)*Vector3.forward;
                return Vector3.Slerp(bone.normalized,open,release)*bone.magnitude;
            }
            var first=k+Turn(a-k,-5+curl);
            var second=first+Turn(b-a,-15+curl);
            var end=second+Turn(tip-b,-29+curl);
            Digit(Vector3.up,Vector3.Cross(Vector3.up,end-second),k,first,second,end,size);
        }
        Hook(P(41,18,-3),P(21,24,21),P(-2,25,33),P(-16,24,18),10.6f,1,1);
        Hook(P(40,-9,-6),P(18,-12,20),P(-7,-14,27),P(-18,-15,10),11.2f,0,0);
        Hook(P(39,-31,-1),P(21,-33,24),P(1,-34,39),P(-15,-34,29),10.5f,2,-4);
        // O mindinho permanece recolhido, livre da corda.
        Hook(P(45,-52,-10),P(35,-53,14),P(17,-54,19),P(12,-53,3),9.3f,6,-6);
        Thumb(P(49,4,-51),P(28,17,-39),P(18,24,-22),
              Mid(P(15,22,-8),P(22,34,-12),release),Vector3.up,13);
    }
    void Cuff(string id,bool left)
    {
        // +Z aponta do antebraÃ§o para o pulso. Os botÃµes seguem o lado de fora.
        void Roll(Color c,params (float z,float r)[] list){
            mesh.Tube(list.Select(x=>R(P(0,0,x.z),x.r,x.r*.945f,c)).ToArray(),Vector3.right,true,true,24,2,.05f);
        }
        void Button(float radius,float z,Color c){
            float s=left?-1:1;
            mesh.Ellipsoid(P(radius*s,0,z),Quaternion.identity,P(5,12,11),Shade(c,.59f),14);
            mesh.Ellipsoid(P((radius+2)*s,0,z),Quaternion.identity,P(5,10,9),c,14);
        }
        if(id=="artillery"){
            var leather=Tone("4B2D23");
            var rim=Tone("975737");
            Roll(skin,(-62,51),(-28,51),(-5,46),(10,41),(19,36));
            Roll(leather,(-66,55),(-62,62),(-24,58),(-14,56),(-9,50));
            Roll(rim,(-60,62),(-57,63),(-54,62),(-51,61));
            Roll(Shade(rim,.9f),(-27,58),(-24,59),(-20,59),(-17,56));
            Button(59,-41,Tone("D8A04C"));
        }
        if(id=="trapper"){
            var cloth=Tone("18272A");var moss=Tone("267254");
            Roll(skin,(-68,54),(-45,58),(-9,53),(7,46),(19,40));
            Roll(cloth,(-78,68),(-73,76),(-64,76),(-22,73),(-16,72),(-10,62),(-7,54));
            Roll(moss,(-70,76),(-67,77),(-59,77),(-56,75));
            Roll(Shade(moss,.82f),(-32,73),(-30,75),(-22,75),(-20,73));
            float s=left?-1:1;
            mesh.Ellipsoid(P(s*74,0,-42),Quaternion.identity,P(6,22,14),Tone("41535A"),12);
            mesh.Ellipsoid(P(s*79,0,-42),Quaternion.identity,P(4,15,8),Tone("96BAA9"),12);
        }
        if(id=="sniper"){
            var cloth=Tone("181A30");var white=Tone("D8D9EB");
            Roll(cloth,(-66,76),(-54,83),(-36,84),(-33,86),(-30,84),(-28,78));
            Roll(white,(-37,79),(-31,80),(-7,76),(-3,74));
            Roll(Shade(white,.78f),(-8,76),(-6,77),(-4,76));
            Button(77,-18,Tone("D5A541"));
            Roll(skin,(-15,53),(-4,48),(10,42),(18,36));
        }
    }
    static Mesh Sculpt(string id,bool left,float t,bool cuff,Color skin)
    {
        var make=new ElencoForms(skin,t,ElencoHands.Anchor(id,left));
        if(cuff)make.Cuff(id,left);
        else switch(id){
            case "artillery":make.Lupus(left);break;
            case "trapper":make.Cage(left);break;
            case "sniper":make.Lince(left);break;
            default:throw new NotSupportedException(id);
        }
        return make.mesh.ToMesh(id+"_"+(cuff?"Cuff":"Hand")+(left?"L":"R"));
    }
    static void Save(Mesh m,string path)
    {
        var previous=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(previous==null)AssetDatabase.CreateAsset(m,path);
        else{
            if(previous.name!=m.name)throw new InvalidOperationException(path);
            EditorUtility.CopySerialized(m,previous);previous.MarkModified();previous.UploadMeshData(false);EditorUtility.SetDirty(previous);
            UnityEngine.Object.DestroyImmediate(m);
        }
    }
    static void Soles(GameObject prefab,string dir,string id)
    {
        var renderer=prefab.GetComponentInChildren<SkinnedMeshRenderer>();
        var anim=prefab.GetComponentInChildren<Animator>();
        var mesh=renderer.sharedMesh;
        var v=mesh.vertices;var bw=mesh.boneWeights;
        var bones=renderer.bones;
        var indices=new List<int>();var side=new List<Vector2>();
        foreach(int segment in new[]{0,1,2,3,4})
        {
            bool left=segment==1||segment==4;
            var foot=anim.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
            if(segment>=3)foot=anim.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
            var support=new HashSet<Transform>(new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.UpperChest,HumanBodyBones.Neck,HumanBodyBones.Head,
                HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightShoulder,HumanBodyBones.LeftShoulder}.Select(anim.GetBoneTransform));
            var eligible=Enumerable.Range(0,v.Length).Where(i=>{
                var bone=bones[bw[i].boneIndex0];
                return bone!=null&&(segment==2?support.Contains(bone):(bone==foot||bone.IsChildOf(foot)));
            }).ToArray();
            if(eligible.Length<30)throw new Exception("Amostra de pÃ© insuficiente "+id);
            var hull=new SortedSet<int>();
            for(int i=0;i<240;i++)
            {
                float dy=1-2*(i+.5f)/240;
                float r=Mathf.Sqrt(1-dy*dy);
                var dir0=new Vector3(r*Mathf.Cos(i*2.39996f),dy,r*Mathf.Sin(i*2.39996f));
                float hi=float.MinValue;int index=0;
                foreach(int k in eligible)
                {
                    float s=Vector3.Dot(v[k],dir0);
                    if(s>hi){hi=s;index=k;}
                }
                hull.Add(index);
            }
            {
                // Sola, tornozelo, mochila e dedos rodam em ossos diferentes.
                // A mÃ£o aberta da pose de referÃªncia nÃ£o cobre todas as falanges.
                foreach(var part in eligible.GroupBy(k=>bw[k].boneIndex0)){
                    int[] local=part.ToArray();
                    int subdivisions=segment>=3?38:72;
                    for(int j=0;j<subdivisions;j++){
                        float y=1-2*(j+.5f)/subdivisions;
                        float z=Mathf.Sqrt(1-y*y);
                        var d=new Vector3(z*Mathf.Cos(j*2.39996f),y,z*Mathf.Sin(j*2.39996f));
                        int best=0;float value=float.NegativeInfinity;
                        foreach(int k in local){float q=Vector3.Dot(v[k],d);if(q>value){best=k;value=q;}}
                        hull.Add(best);
                    }
                }
            }
            foreach(int k in hull){indices.Add(k);side.Add(new Vector2(left?1:0,segment>=3?2:segment==2?1:0));}
        }
        var proxy=new Mesh{name=id+"_Soles"};
        proxy.vertices=indices.Select(i=>v[i]).ToArray();
        proxy.uv=side.ToArray();
        proxy.bindposes=mesh.bindposes;
        proxy.boneWeights=indices.Select(i=>bw[i]).ToArray();
        proxy.SetIndices(Enumerable.Range(0,indices.Count).ToArray(),MeshTopology.Points,0);
        Save(proxy,dir+proxy.name+".asset");
        Debug.Log($"ELENCO soles {id} {indices.Count}v");
    }
    // Amostra das solas para os modelos sem mÃ£os esculpidas (Riot, Mr.S e Ekko).
    // SÃ³ lÃª a malha original; nÃ£o altera FBX, avatar nem clips.
    [MenuItem("FPS-LAN/Elenco: gerar amostras das solas (Riot, Mr.S, Ekko)")]
    static void SolesMenu()
    {
        if(Application.isPlaying)throw new InvalidOperationException();
        foreach(string id in new[]{"shotgunner","sprayer","gunslinger"})
        {
            var prefab=Resources.Load<GameObject>("Characters/"+id);
            string path=AssetDatabase.GetAssetPath(prefab);
            if(!path.StartsWith("Assets/_Game/Characters/")||!path.EndsWith("/"+id+".prefab"))throw new Exception(path);
            Soles(prefab,path.Substring(0,path.LastIndexOf('/')+1),id);
        }
        AssetDatabase.SaveAssets();
        System.IO.File.WriteAllText("Provas/Elenco/bin/solas.estado","ok "+DateTime.Now.ToString("HH:mm:ss"));
    }
    // Lince com a mesma locomoÃ§Ã£o da Riot (Idle, Walk, Run e Jump procedurais).
    // SÃ³ troca os clips dentro do override do Lince; o controlador e os FBX ficam iguais.
    [MenuItem("FPS-LAN/Elenco: Lince com a locomoÃ§Ã£o da Riot")]
    static void LinceLikeRiot()
    {
        if(Application.isPlaying)throw new InvalidOperationException();
        const string target="Assets/_Game/Characters/Lince/Resources/Characters/sniper_Locomotion.overrideController";
        var over=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(target);
        if(!over)throw new Exception(target);
        AnimationClip Clip(string file)=>AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Characters/Lince/Animations/Procedural/"+file)
            .OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
        var map=new Dictionary<string,AnimationClip>{{"@RifleIdle.fbx",Clip("Lince@Idle.fbx")},{"@RifleWalk.fbx",Clip("Lince@Walk.fbx")},
            {"@RifleRun.fbx",Clip("Lince@Run.fbx")},{"@RifleJump.fbx",Clip("Lince@Jump.fbx")}};
        var pairs=new List<KeyValuePair<AnimationClip,AnimationClip>>();
        over.GetOverrides(pairs);
        var log=new List<string>();
        for(int i=0;i<pairs.Count;i++){
            string path=AssetDatabase.GetAssetPath(pairs[i].Key);
            foreach(var m in map) if(path.EndsWith(m.Key)){pairs[i]=new KeyValuePair<AnimationClip,AnimationClip>(pairs[i].Key,m.Value);log.Add(pairs[i].Key.name+"->"+m.Value.name);}
        }
        over.ApplyOverrides(pairs);
        EditorUtility.SetDirty(over);
        AssetDatabase.SaveAssets();
        System.IO.File.WriteAllText("Provas/Elenco/bin/lince.estado","ok "+string.Join(", ",log));
    }
    static void Locomotion(GameObject prefab,string dir)
    {
        // O primeiro ensaio do clip RifleRun desloca a anca de lado e enterra um pÃ© no chÃ£o.
        // Conserva as duas camadas e troca apenas o ciclo dentro desta instÃ¢ncia do Lince.
        var controller=prefab.GetComponentInChildren<Animator>().runtimeAnimatorController;
        string target=dir+"sniper_Locomotion.overrideController";
        if(AssetDatabase.LoadMainAssetAtPath(target))return;
        var old=controller.animationClips.First(c=>AssetDatabase.GetAssetPath(c).EndsWith("@RifleRun.fbx"));
        var run=AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Characters/Lince/Animations/Procedural/Lince@Run.fbx")
            .OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
        var variation=new AnimatorOverrideController(controller){name="sniper_Locomotion"};
        variation[old]=run;
        AssetDatabase.CreateAsset(variation,target);
    }
    public static void Bake(string id,bool onlySupport=false)
    {
        if(Application.isPlaying||!Application.isBatchMode||id=="shotgunner")throw new InvalidOperationException();
        var prefab=Resources.Load<GameObject>("Characters/"+id);
        string path=AssetDatabase.GetAssetPath(prefab);
        if(!path.StartsWith("Assets/_Game/Characters/")||!path.EndsWith("/"+id+".prefab"))throw new Exception(path);
        string dir=path.Substring(0,path.LastIndexOf('/')+1);
        if(onlySupport){ Soles(prefab,dir,id);AssetDatabase.SaveAssets();return; }
        var b=BrawlerRegistry.FindById(id);
        var skin=StylizedHands.For(b,b.thirdPerson.look).skin;
        if(id=="sniper")skin=Tone("673824");
        if(id=="artillery")skin=Tone("96523B");
        if(id=="trapper")skin=Tone("783E30");
        foreach(bool left in new[]{false,true}){
            var hand=Sculpt(id,left,0,false,skin);
            var bounds=hand.bounds;
            if(id=="artillery"||(id=="sniper"&&left)||(id=="trapper"&&!left)){
                int steps=id=="trapper"?4:1;
                var v=hand.vertices;var n=hand.normals;
                for(int step=1;step<=steps;step++){
                    float t=(float)step/steps;
                    var alt=Sculpt(id,left,t,false,skin);
                    Vector3[] delta=alt.vertices,dn=alt.normals;
                    if(delta.Length!=v.Length) throw new Exception("Topologia da mÃ£o "+id);
                    for(int j=0;j<v.Length;j++){delta[j]-=v[j];dn[j]-=n[j];}
                    hand.AddBlendShapeFrame("Relaxar",100*t,delta,dn,null);
                    bounds.Encapsulate(alt.bounds);
                    UnityEngine.Object.DestroyImmediate(alt);
                }
                hand.bounds=bounds;
            }
            var cuff=Sculpt(id,left,0,true,skin);
            if(hand.vertexCount<500 || cuff.vertexCount<30)throw new Exception("Geometria incompleta "+id);
            Debug.Log($"ELENCO {hand.name} {hand.vertexCount}v {cuff.name} {cuff.vertexCount}v");
            Save(hand,dir+hand.name+".asset");Save(cuff,dir+cuff.name+".asset");
        }
        Soles(prefab,dir,id);
        if(id=="sniper")Locomotion(prefab,dir);
        AssetDatabase.SaveAssets();
    }
}
