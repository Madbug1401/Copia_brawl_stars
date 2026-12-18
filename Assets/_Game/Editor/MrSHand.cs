using System;
using System.Collections.Generic;
using UnityEngine;
using FPSLAN;

// Apenas no Editor. Gaiola em mm, no referencial da lata direita.
// +X ÃƒÂ© o dorso da mÃƒÂ£o, +Y aponta para o botÃƒÂ£o e +Z para a frente.
internal sealed class MrSHand
{
    // O quarto valor guarda o tom local, interpolado juntamente com a pele.
    readonly List<Vector4> points = new List<Vector4>();
    readonly List<int> faces = new List<int>();
    readonly List<(Vector3 centre, Vector3 normal, Vector3 width, float size)> nails =
        new List<(Vector3, Vector3, Vector3, float)>();

    int Vertex(Vector3 p, float shade = 1)
    {
        points.Add(new Vector4(p.x, p.y, p.z, shade));
        return points.Count - 1;
    }

    void Quad(int a, int b, int c, int d)
    {
        faces.Add(a); faces.Add(b); faces.Add(c); faces.Add(d);
    }

    void Join(int[] a, int[] b)
    {
        for (int i = 0; i < a.Length; i++)
        {
            int j = (i + 1) % a.Length;
            Quad(a[i], a[j], b[j], b[i]);
        }
    }

    void Close(int[] loop, int centre)
    {
        for (int i = 0; i < loop.Length; i += 2)
            Quad(centre, loop[i], loop[i + 1], loop[(i + 2) % loop.Length]);
    }

    // Duas passagens de Catmull-Clark arredondam tambÃƒÂ©m as uniÃƒÂµes entre os dedos.
    // Arestas partilhadas tÃƒÂªm de ser percorridas uma vez em cada sentido.
    void Subdivide()
    {
        int count = points.Count;
        var edges = new Dictionary<(int, int), int>();
        var sums = new Vector4[count];
        var degree = new int[count];
        var cage = faces.ToArray();
        faces.Clear();
        int[] mid = new int[4];
        for (int i = 0; i < cage.Length; i += 4)
        {
            var face = Vector4.zero;
            for (int j = 0; j < 4; j++) face += points[cage[i + j]];
            face *= .25f;
            int f = points.Count;
            points.Add(face);
            for (int j = 0; j < 4; j++)
            {
                int a = cage[i + j], b = cage[i + (j + 1) % 4];
                sums[a] += face + points[a] + points[b];
                degree[a]++;
                if (edges.TryGetValue((b, a), out int e))
                {
                    points[e] = (points[e] + face) * .25f;
                    edges.Remove((b, a));
                }
                else
                {
                    e = points.Count;
                    edges.Add((a, b), e);
                    points.Add(points[a] + points[b] + face);
                }
                mid[j] = e;
            }
            for (int j = 0; j < 4; j++)
                Quad(cage[i + j], mid[j], f, mid[(j + 3) % 4]);
        }
        if (edges.Count != 0) throw new InvalidOperationException("Abertura na pele do Mr.S");
        for (int i = 0; i < count; i++)
        {
            int n = degree[i];
            if (n < 3) throw new InvalidOperationException("VÃƒÂ©rtice solto na mÃƒÂ£o do Mr.S");
            points[i] = ((n - 3) * points[i] + sums[i] / n) / n;
        }
    }

    // A face interna e o dorso unem-se nas laterais e nas comissuras.
    // As ÃƒÂºltimas secÃƒÂ§ÃƒÂµes da palma sÃƒÂ£o comuns ÃƒÂ s duas perspetivas.
    void Palm(bool view, bool pressed)
    {
        var wrist = 1000 * (view ? ViewModelRig.SprayViewWrist(false) : ElencoHands.SprayWrist(false));
        var back = new int[6,9];
        var palm = new int[6,9];
        var web = new int[5];
        int[] previous = null;
        float[] y = { -33,-22,-11,0,13,33,43,46,52 };
        float[] z = { -15,-9,-3,1,2,-4,-12,-24,-48 };

        void Section(int k, Vector3 centre, Vector3 up, Vector3 outside, float depth)
        {
            int[] loop = new int[20];
            for (int j = 0; j <= 8; j++)
            {
                float h = (j - 4) * .25f;
                float shape = 1 - .14f*h*h - .38f*h*h*h*h;
                Vector3 p = centre + h * up;
                Vector3 d = depth * shape * outside;
                // EminÃƒÂªncias tenar e hipotenar, com a concavidade da palma entre ambas.
                Vector3 inside = p - d;
                if (k == 2 || k == 3)
                {
                    // Abrir espaÃƒÂ§o para a base larga do polegar sem dobrar a pele
                    // por baixo dela, mesmo com a inclinaÃƒÂ§ÃƒÂ£o do punho da manga.
                    float t = Mathf.Clamp01(1 - Mathf.Abs(h)*1.65f);
                    if (k == 2)
                    {
                        inside.x = Mathf.Lerp(inside.x, 40, 1 - h*h);
                        inside.z -= (view ? 8 : 3)*t;
                    }
                    else inside.x = Mathf.Lerp(inside.x, 34, t);
                    inside.y -= (k == 2 ? 8 : 13)*t;
                    if (j == 3 || j == 5) inside.y += Mathf.Sign(h)*4;
                }
                // A pele sobe do dorso atÃƒÂ© ÃƒÂ  raiz do indicador sem voltar
                // para trÃƒÂ¡s na junÃƒÂ§ÃƒÂ£o com a primeira falange.
                if (k == 4 && j >= 7)
                {
                    p = j == 7 ? new Vector3(59,39,-48) : new Vector3(55,45,-57);
                    inside = p - d;
                }
                if (k == 5)
                {
                    // A fila dos nÃƒÂ³s descreve um arco. O indicador levanta-se antes
                    // dos outros dedos, o mÃƒÂ­nimo comeÃƒÂ§a mais perto do pulso.
                    p = new Vector3(j == 8 ? 52 : j == 7 ? 56 : j == 5 ? 66 : 60, y[j], z[j]);
                    d = Vector3.right * ((j & 1) == 1 ? 18 : 12);
                    if (j == 0 || j == 8) d *= .68f;
                    inside = p - d;
                }
                back[k,j] = loop[j] = Vertex(p + d, (j & 1) != 0 ? 1.045f : .96f);
                // O ponto central do recorte ÃƒÂ© substituÃƒÂ­do pela raiz do polegar.
                if (k != 3 || j != 4)
                    palm[k,j] = loop[18-j] = Vertex(inside, 1.08f);
            }
            int Rim(int j, float sign) => Vertex(
                .5f * ((Vector3)points[back[k,j]] + (Vector3)points[palm[k,j]]) + sign * 3 * up.normalized);
            loop[9] = Rim(8, 1);
            loop[19] = Rim(0, -1);
            if (k == 0)
            {
                Array.Reverse(loop);
                Close(loop, Vertex(centre));
                Array.Reverse(loop);
            }
            else
            {
                for (int i = 0; i < 20; i++)
                {
                    if ((k == 3 || k == 4) && (i == 13 || i == 14)) continue;
                    int next = (i + 1) % 20;
                    Quad(previous[i], previous[next], loop[next], loop[i]);
                }
            }
            previous = loop;
            if (k != 5) return;
            web[0] = loop[19]; web[4] = loop[9];
            for (int i = 1; i < 4; i++)
                web[i] = Vertex(.5f * ((Vector3)points[back[5,2*i]] + (Vector3)points[palm[5,2*i]]), .83f);
        }

        if (view)
        {
            var axis = new Vector3(125,-300,-164).normalized;
            var radial = Vector3.ProjectOnPlane(Vector3.right,axis).normalized;
            var across = Vector3.Cross(radial,axis);
            Section(0, wrist + axis * 28, across * 29, radial, 23);
            Section(1, wrist, across * 34, radial, 27);
        }
        else
        {
            Section(0, wrist + new Vector3(-11,-7,-40), Vector3.up*30, Vector3.right, 25);
            Section(1, wrist + new Vector3(3,-3,-18), Vector3.up*36, Vector3.right, 27);
        }
        Section(2, view ? new Vector3(60,-10,-70) : wrist + new Vector3(5,2,0),
            view ? new Vector3(4,36,-18) : new Vector3(0,39,-8), Vector3.right, 27);
        Section(3, new Vector3(57,4,-54), new Vector3(1,42,-16), Vector3.right, 25);
        Section(4, new Vector3(61,10,-32), new Vector3(0,46,-11), Vector3.right, 22);
        Section(5, Vector3.zero, Vector3.up, Vector3.right, 15);

        int[] Base(int i)
        {
            int j = 2*i + 1;
            return new[]{ back[5,j],back[5,j+1],web[i+1],palm[5,j+1],
                          palm[5,j],palm[5,j-1],web[i],back[5,j-1] };
        }

        Curl(Base(0), -22, -7, 86, 9.7f, -4);
        Curl(Base(1),   4,  1, 104, 11.3f, -6);
        Middle(Base(2));
        Thumb(new[]{palm[2,4],palm[2,3],palm[3,3],palm[4,3],
                    palm[4,4],palm[4,5],palm[3,5],palm[2,5]});

        // A mÃƒÂ£o fecha mais acima na lata. A base do indicador sobe com a palma.
        for (int i = 0; i < points.Count; i++)
        {
            var v = points[i];
            v.y += 12.4f;
            if (v.x > 0 && v.z < 0)
            {
                float cup = Mathf.SmoothStep(0,1,-v.z/30) * Mathf.SmoothStep(0,1,v.x/34);
                v.x -= 6*cup;
                v.z += 5*cup;
            }
            points[i] = v;
        }
        for (int i = 0; i < nails.Count; i++)
        {
            var nail = nails[i];
            nail.centre.y += 12.4f;
            nails[i] = nail;
        }
        Index(Base(3), pressed);
    }

    // SecÃƒÂ§ÃƒÂ£o ovoidal, ligeiramente achatada no dorso e mais cheia na polpa.
    int[] Ring(int[] root, Vector3 p, Vector3 normal, Vector3 across,
               float width, float depth, float shade = 1)
    {
        var ring = new int[8];
        for (int j = 0; j < 8; j++)
        {
            float a = j * Mathf.PI * .25f;
            float u = Mathf.Cos(a), v = Mathf.Sin(a);
            float thickness = u > 0 ? 1.06f : 1.12f;
            if ((j & 1) == 1) thickness += .085f;
            var offset = thickness * u * depth * normal + 1.105f * v * width * across;
            ring[j] = Vertex(p + offset, shade + .04f * Mathf.Max(0,-u));
        }
        Join(root, ring);
        return ring;
    }

    void Tip(int[] ring, Vector3 p, Vector3 n, Vector3 w, float radius)
    {
        Vector3 along = Vector3.Cross(n,w);
        nails.Add((p - along * (radius * .32f), n, w, radius));
        ring = Ring(ring, p + along * (.45f*radius), n, w, radius*.88f, radius*.76f, 1.035f);
        ring = Ring(ring, p + along * (.83f*radius), n, w, radius*.56f, radius*.44f, 1.04f);
        Close(ring, Vertex(p + along * radius, 1.05f));
    }

    // A falange proximal ÃƒÂ© mais comprida. As duas articulaÃƒÂ§ÃƒÂµes tÃƒÂªm
    // alargamento lateral e uma ligeira prega junto ÃƒÂ  pele que dobra.
    void Curl(int[] ring, float height, float start, float end, float size, float drop)
    {
        var up = Vector3.up;
        Vector3 centre = default, n = default;
        void At(float t, float width, float depth, float lift, float tone = 1)
        {
            float a = Mathf.Lerp(start, end, t) * Mathf.Deg2Rad;
            n = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            centre = n * (46.5f + depth*size + lift);
            centre.y = height + drop*t + 2.2f*Mathf.Sin(Mathf.PI*t);
            ring = Ring(ring, centre,n,up,width*size,depth*size,tone);
        }
        At(.14f,1.02f,1.07f,.95f);
        At(.34f,.96f,.96f,.7f);
        At(.43f,1.02f,1.04f,1.65f,1.05f);
        At(.49f,1.01f,1.02f,1.3f);
        At(.54f,.91f,.91f,.65f,.87f);
        At(.67f,.91f,.90f,.7f);
        At(.75f,.95f,.95f,1.2f,1.035f);
        At(.79f,.86f,.87f,.9f,.93f);
        At(.88f,.86f,.85f,.5f);
        At(1,.84f,.83f,.4f,1.03f);
        Tip(ring,centre,n,up,size*.87f);
    }

    // Leva o nÃƒÂ³ do mÃƒÂ©dio ao lado do indicador. A polpa fecha no ombro da lata.
    void Middle(int[] ring)
    {
        Vector3 p=default,n=default,w=default;
        void At(float angle,float radius,float height,float rise,float size,float tone=1)
        {
            float a=angle*Mathf.Deg2Rad;
            n=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            p=n*radius+Vector3.up*height;
            w=Quaternion.AngleAxis(-rise,n)*Vector3.up;
            ring=Ring(ring,p,n,w,size,size*.98f,tone);
        }
        At(6,70,45,40,14.1f);
        At(16,70,56,36,13.1f);
        At(25,67,62,18,12.6f);
        At(34,62,63,0,12.6f,1.05f);
        At(42,57,59,-24,11.6f,.94f);
        At(53,55,50,-32,11.4f);
        At(65,57,41,-21,11.6f,1.03f);
        At(73,58,38,-15,10.9f,.95f);
        At(84,58,35,-12,10.6f);
        At(95,57,33,-9,10.3f);
        Tip(ring,p,n,w,10.1f);
    }

    void Index(int[] ring, bool pressed)
    {
        // TrÃƒÂªs falanges rÃƒÂ­gidas no plano que passa pelo centro do botÃƒÂ£o.
        // Os comprimentos sÃƒÂ£o constantes. SÃƒÂ³ os ÃƒÂ¢ngulos nas juntas mudam.
        var plane = Quaternion.AngleAxis(28, Vector3.up);
        var across = plane * Vector3.back;
        var knuckle = plane * new Vector3(60,60.4f,0);
        float mcp = pressed ? 25 : 24;
        float pip = mcp + 35;
        float dip = pip + (pressed ? 30.5f : 27);
        Vector3 Normal(float angle) =>
            plane * (Quaternion.AngleAxis(angle,Vector3.forward) * Vector3.right);
        Vector3 Axis(float angle) => Vector3.Cross(Normal(angle),across);

        Vector3 a = Axis(mcp), b = Axis(pip), c = Axis(dip);
        Vector3 first = knuckle + 42*a, second = first + 26*b, tip = second + 13*c;

        void Shaft(Vector3 p, float angle, float radius, float tone = 1)
        {
            ring = Ring(ring,p,Normal(angle),across,radius,radius*.98f,tone);
        }
        void Joint(Vector3 p, float from, float to, float radius)
        {
            // A bissetriz une os dois troÃƒÂ§os sem curvar os eixos das falanges.
            float half = (to-from)*.5f;
            float depth = radius / Mathf.Cos(half*Mathf.Deg2Rad);
            ring = Ring(ring,p,Normal(from+half),across,radius*1.035f,depth,1.045f);
        }

        Shaft(knuckle + 15*a,mcp,13.8f);
        Shaft(knuckle + 22*a,mcp,12.4f);
        Shaft(first - 12*a,mcp,12.1f);
        Shaft(first - 5*a,mcp,12.2f);
        Joint(first,mcp,pip,12.3f);
        Shaft(first + 5*b,pip,11.7f,.94f);
        Shaft(first + 10*b,pip,11.6f);
        Shaft(second - 11*b,pip,11.35f);
        Shaft(second - 7*b,pip,11.4f);
        Joint(second,pip,dip,11.45f);
        Shaft(second + 7*c,dip,11.05f,.95f);
        Shaft(second + 10*c,dip,11.1f);
        Shaft(tip,dip,11.1f);
        Tip(ring,tip,Normal(dip),across,11.05f);
    }

    void Thumb(int[] ring)
    {
        // O polegar parte da face interna e roda em oposiÃƒÂ§ÃƒÂ£o aos outros dedos.
        Vector3 p = default, n = default, w = default;
        void At(float x, float y, float z, float yaw, float rise, float size, float shade = 1)
        {
            p = new Vector3(x,y,z);
            var rot = Quaternion.Euler(0,yaw,0) * Quaternion.AngleAxis(-rise, Vector3.forward);
            n = rot * Vector3.back;
            w = rot * Vector3.down;
            ring = Ring(ring,p,n,w,size,size*.91f,shade);
        }
        At(22,-19,-59,-9, 4,19f);
        At(13,-21,-62,-3, 6,17.6f);
        At( 5,-20,-63, 3,12,16.6f,1.03f);
        At(-2,-18,-63, 8,18,15.9f);
        At(-8,-16,-62,12,23,15.1f,.94f);
        At(-16,-12,-60,17,29,14.6f);
        At(-22,-8,-56,23,36,14.2f,1.045f);
        At(-26,-5,-54,27,40,14.0f);
        At(-30,-1,-51,32,44,13.5f,.95f);
        At(-34, 4,-48,36,48,13.3f);
        At(-37,10,-45,40,51,13.1f);
        Tip(ring,p,n,w,13);
    }

    // Unhas e cutÃƒÂ­culas na prÃƒÂ³pria superfÃƒÂ­cie, sem peÃƒÂ§as soltas ao animar.
    Color Pigment(ref Vector3 p, Color skin)
    {
        // No shader Toon o alfa da cor controla o brilho especular.
        skin.a = .23f;
        foreach (var nail in nails)
        {
            var v = (p - nail.centre) / nail.size;
            if (v.sqrMagnitude > 2.6f || Vector3.Dot(v,nail.normal) < .54f) continue;
            float u = Vector3.Dot(v,nail.width) / .72f;
            float t = Vector3.Dot(v,Vector3.Cross(nail.normal,nail.width)) / .84f;
            float r = u*u*u*u + t*t*t*t;
            if (r > 2.4f) continue;
            float plate = Mathf.SmoothStep(0,1,(1.35f-r)*1.8f);
            p += nail.normal * (.55f*plate);
            var colour = Color.Lerp(new Color32(157,92,74,158),new Color32(190,125,103,183),
                Mathf.Clamp01((t+.1f)*.85f));
            return Color.Lerp(skin * Mathf.Lerp(.86f,1,(r-1)*.8f),colour,plate);
        }
        return skin;
    }

    // Evita que a face interna da mÃƒÂ£o entre na parede ou no rebordo da lata.
    static void Contact(ref Vector3 p)
    {
        if (p.y > 77) return;
        float radius = 46.4f + .95f * Mathf.SmoothStep(0,1,(p.y-44)/7);
        if (p.y > 54) radius = Mathf.Lerp(47.35f,36,(p.y-54)/14);
        if (p.y > 68) radius = Mathf.Lerp(36,20,(p.y-68)/9);
        float d = Mathf.Sqrt(p.x*p.x + p.z*p.z);
        float scale = (radius + .5f*(d-radius + Mathf.Sqrt((d-radius)*(d-radius)+1))) / d;
        p.x *= scale;
        p.z *= scale;
    }

    public static Mesh Create(bool view, bool left, Color skin, bool pressed)
    {
        var hand = new MrSHand();
        hand.Palm(view, pressed);
        hand.Subdivide();
        hand.Subdivide();
        var vertices = new Vector3[hand.points.Count];
        var colours = new Color32[vertices.Length];
        var indices = new List<int>();
        var rot = view ? Quaternion.identity : ElencoHands.SprayAngle(left);
        Vector3 wrist = 1000 * (view ? ViewModelRig.SprayViewWrist(left) : ElencoHands.SprayWrist(left));
        Vector3 anchor = wrist + new Vector3(left ? 6 : -6,12.4f,5);
        var seat = WeaponModels.SpraySeat(left);
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = hand.points[i];
            Contact(ref v);
            var c = hand.Pigment(ref v, skin * hand.points[i].w);
            colours[i] = c;
            // O dorso roda em torno da lata. A manga e a base do pulso ficam fixas.
            float grip = Mathf.SmoothStep(0,1,(v.z + 82 + Mathf.Max(0,40-Mathf.Abs(v.x)))/42f);
            float turn = Mathf.SmoothStep(0,1,(v.y+32f)/118f);
            // A base do polegar e o lado do punho não acompanham a rotação do indicador.
            turn *= Mathf.SmoothStep(0,1,(v.z+85f)/58f);
            v = Quaternion.AngleAxis((view ? 32f : 9f)*turn, Vector3.up)*v;
            if (left) v.x = -v.x;
            // A pega acompanha o eixo da lata. O pulso continua preso ÃƒÂ  manga.
            Vector3 seated = seat.MultiplyPoint3x4(rot * v * .001f);
            vertices[i] = Vector3.Lerp(rot * ((v + wrist - anchor) * .001f), seated, grip);
        }
        for (int i = 0; i < hand.faces.Count; i += 4)
        {
            int a = hand.faces[i], b = hand.faces[i+1], c = hand.faces[i+2], d = hand.faces[i+3];
            if (left) (b,d) = (d,b);
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }
        var mesh = new Mesh { vertices = vertices, colors32 = colours };
        mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
