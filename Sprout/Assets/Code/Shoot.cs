using System.Collections.Generic;
using UnityEngine;

namespace Sprout
{
    // One draw per shoot. Texture coordinates carry the leaf atlas UV or cylindrical bark UV,
    // plus a surface discriminator so the leaf and its stalk share one material.
    public sealed class Shoot : MonoBehaviour
    {
        const int Sides = 9;
        readonly List<Vector3> vertices = new(2400), normals = new(2400), uv = new(2400);
        readonly List<int> triangles = new(12500);
        readonly List<Color> colors = new(2400);
        readonly List<Vector4> tangents = new(2400);
        List<Node> path;
        Mesh mesh;
        float speed, age, size;
        int seed;
        // Resolved once so unfolding leaves don't switch sides as their neighbours expand.
        readonly Dictionary<int,(int index, float side)> placements = new();
        static readonly Color Wood = new(.12f,.045f,.016f);
        static readonly Color Sap = new(.155f,.144f,.027f);
        static readonly Color Bud = new(.29f,.36f,.054f);

        // Midrib attachment, top and safe half-width in LeafSet004, measured in source pixels.
        static readonly Vector4[] Blades = {
            new(231,357,41,128), new(504,379,42,139), new(789,375,59,142),
            new(245,842,540,124), new(527,878,552,123), new(798,842,560,133)
        };

        public void Init(List<Node> nodes, Material material, float metresPerSecond, float width, float delay,
                         List<(Vector3 center, float radius)> crown)
        {
            path = nodes;
            speed = metresPerSecond;
            age = -delay;
            size = width;
            seed = Mathf.RoundToInt(delay*3103 + nodes[0].position.x*435 + nodes[0].position.z*1619);
            mesh = new Mesh { name = "Living shoot" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            PlanLeaves(crown);
        }

#if UNITY_EDITOR
        public void PreviewTime(float seconds) => RenderAt(Mathf.Max(0, age + seconds));
#endif
        void OnDestroy() { if (mesh) Destroy(mesh); }

        void Update()
        {
            age += Time.deltaTime;
            if (age < 0) return;
            RenderAt(age);
            if (age * speed >= path[^1].length + speed * 1.05f) enabled = false;
        }

        // A bud must have the same shape on every frame, even while other shoots sprout.
        float Sample(int index, int channel)
        {
            uint x = (uint)(seed + index * 227 + channel * 7919);
            x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16;
            return (x & 65535) / 65535f;
        }

        void Vertex(Vector3 v, Vector3 n, Color tint, Vector3 tex, Vector3 tangent)
        {
            vertices.Add(v); normals.Add(n); colors.Add(tint); uv.Add(tex);
            tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));
        }

        void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(c); triangles.Add(b); triangles.Add(d);
        }

        int Ring(Vector3 center, Vector3 axis, Vector3 across, float radius, Color tint,
                 float distance, int count, int previous)
        {
            int first = vertices.Count;
            Vector3 top = Vector3.Cross(axis, across);
            for (int j = 0; j <= count; j++)
            {
                float u = j / (float)count;
                float theta = u * 2 * Mathf.PI;
                var n = top * Mathf.Cos(theta) + across * Mathf.Sin(theta);
                float r = radius * (1 + .043f * Mathf.Cos(3 * theta + distance * 65));
                Vertex(center + n * r, n, tint, new Vector3(u, distance * 95, 0), axis);
                if (previous >= 0 && j > 0) Quad(previous+j-1, previous+j, first+j-1, first+j);
            }
            return first;
        }

        float BladeLength(int index, float fraction) =>
            (.031f + .014f * Sample(index,1)) * Mathf.Lerp(.76f,1,size) * (1 - .38f * fraction * fraction);

        Vector3 LeafDirection(Vector3 dir, Vector3 side, int index, float handed) =>
            (side * handed + dir * (.02f + 1.1f * Sample(index,2))).normalized;

        void PlanLeaves(List<(Vector3 center, float radius)> crown)
        {
            float next = .008f + .009f*Sample(0,13);
            int index = 0;
            for (int i=1; i<path.Count; i++)
            {
                var p = path[i];
                if (p.length < next ||
                    Vector3.Dot(p.normal, path[Mathf.Min(i+3,path.Count-1)].normal) <= .94f ||
                    Vector3.Dot(p.normal, path[Mathf.Max(i-3,0)].normal) <= .94f) continue;
                var dir = (path[Mathf.Min(i+1,path.Count-1)].position - path[i-1].position).normalized;
                var side = Vector3.Cross(p.normal,dir).normalized;
                float length = BladeLength(index,p.length/path[^1].length);
                float sign = (index+seed)%2 == 0 ? 1 : -1;
                for (int attempt=0; attempt<2; attempt++,sign=-sign)
                {
                    Vector3 outward = LeafDirection(dir,side,index,sign);
                    Vector3 center = p.position + length * (outward*.65f + p.normal*.36f);
                    float radius = length * .36f;
                    bool crowded = false;
                    foreach (var other in crown)
                    {
                        float gap = radius+other.radius;
                        if ((center-other.center).sqrMagnitude < gap*gap) { crowded = true; break; }
                    }
                    if (crowded) continue;
                    placements.Add(i,(index,sign));
                    crown.Add((center,radius));
                    break;
                }
                next = p.length + .019f + .014f*Sample(index,14);
                index++;
            }
        }

        void Leaf(Node node, Vector3 dir, Vector3 side, int index, float t, float fraction, float handed)
        {
            var a = Blades[Mathf.Min(Blades.Length-1,(int)(Sample(index,0)*Blades.Length))];
            Vector3 normal = node.normal;
            float scale = BladeLength(index,fraction) * Mathf.Sqrt(t);
            var outwards = LeafDirection(dir,side,index,handed);
            // An arched petiole carries the base above the supporting surface.
            Vector3 root = node.position;
            float lift = .105f + .14f * Sample(index,3);
            Vector3 basePoint = root + scale * (outwards * .24f + normal * lift);
            Vector3 control = root + scale * (.055f * outwards + .87f * lift * normal);
            int prev = -1;
            for (int j = 0; j < 5; j++)
            {
                float u = j * .25f;
                var p = Vector3.Lerp(root,control,u);
                var q = Vector3.Lerp(control,basePoint,u);
                var axis = (q-p).normalized;
                prev = Ring(Vector3.Lerp(p,q,u),axis,Vector3.Cross(normal,outwards).normalized,
                    scale * (.018f - .0085f * u), Color.Lerp(Wood,Sap,u),u*.012f,5,prev);
            }

            float opening = Mathf.SmoothStep(0,1,t);
            var forward = (outwards + dir * (.44f * Sample(index,4) - .22f)
                + normal * (.10f + .36f * Sample(index,5) + .85f * (1-opening))).normalized;
            Vector3 right = Vector3.Cross(forward,normal).normalized;
            Vector3 up = Vector3.Cross(right,forward).normalized;
            float twist = (Sample(index,6) - .5f) * 1.12f;
            float bow = .065f + .10f * Sample(index,7);
            float width = .79f + .21f * Sample(index,8);
            float curl = (Sample(index,9) - .56f) * .14f;
            float fresh = Mathf.Clamp01(.10f + .83f*fraction + .63f*(1-opening) + .64f*(Sample(index,10)-.5f));
            Color tint = Color.Lerp(new Color(.52f,.68f,1.02f),new Color(2.48f,2.07f,1.19f),fresh);
            int start = vertices.Count;
            const int Rows = 10, Cols = 6;
            for (int j = 0; j <= Rows; j++)
            {
                // Extend past the petiole junction to include both small lobes of the leaf base.
                float f = Mathf.Lerp(-.072f,1.02f,j/(float)Rows);
                float curve = Mathf.Sin(Mathf.PI * f);
                var center = basePoint + scale * (forward*f + up*(bow*curve - .09f*f*f)
                                  + right * (curl * curve));
                float roll = twist * (.25f + f) + .13f * Mathf.Sin(f * 5 + index);
                var span = right * Mathf.Cos(roll) + up * Mathf.Sin(roll);
                var fold = up * Mathf.Cos(roll) - right * Mathf.Sin(roll);
                for (int k = 0; k <= Cols; k++)
                {
                    float x = k * (2f/Cols) - 1;
                    float run = (a.y - a.z);
                    float spread = a.w * x / run;
                    float crease = Mathf.Abs(spread) * (.09f + (1-opening)*.68f);
                    float undulation = .012f * x*x * Mathf.Sin(f*14 + index*2.7f + x);
                    Vector3 point = center + scale * (span*(spread * width * (.23f + .77f*opening))
                        + fold*(crease + undulation - .046f*x*x));
                    // Limit droop at the table, including the underside of a rolling leaf.
                    float h = Vector3.Dot(point-root,normal);
                    point += normal * Mathf.Max(0,-.001f-h);
                    var tex = new Vector3((a.x+x*a.w)/1024f, 1-(a.y-f*run)/1024f, 1);
                    Vertex(point, up, tint * (.79f + .21f * Mathf.Clamp01(f*3)), tex, span);
                    if (k>0 && j>0)
                    {
                        int b = vertices.Count - 1;
                        Quad(b-Cols-2, b-Cols-1, b-1, b);
                    }
                }
            }
            // Build the normal-map frame from the actual curled surface, not a flat card.
            for (int j=0; j<=Rows; j++)
            for (int k=0; k<=Cols; k++)
            {
                int v = start + j*(Cols+1) + k;
                Vector3 dx = vertices[k==Cols?v:v+1] - vertices[k==0?v:v-1];
                Vector3 dy = vertices[j==Rows?v:v+Cols+1] - vertices[j==0?v:v-Cols-1];
                Vector3 tangent = dx.normalized;
                Vector3 n = Vector3.Cross(dx,dy).normalized;
                normals[v] = n.sqrMagnitude < .5f ? up : n;
                tangents[v] = new Vector4(tangent.x,tangent.y,tangent.z,1);
            }
        }

        public void RenderAt(float seconds)
        {
            vertices.Clear(); normals.Clear(); triangles.Clear(); colors.Clear(); uv.Clear(); tangents.Clear();
            float distance = seconds * speed;
            float total = path[^1].length;
            int previous = -1;
            for (int i = 0; i < path.Count; i++)
            {
                Node p = path[i];
                bool tip = p.length > distance;
                if (tip)
                {
                    if (i == 0 || distance <= path[i-1].length) break;
                    var a = path[i-1];
                    float u = Mathf.InverseLerp(a.length, p.length, distance);
                    p = new Node(Vector3.Lerp(a.position,p.position,u), Vector3.Slerp(a.normal,p.normal,u), distance);
                }
                var dir = (path[Mathf.Min(i+1,path.Count-1)].position - path[Mathf.Max(i-1,0)].position).normalized;
                var side = Vector3.Cross(p.normal, dir).normalized;
                float fraction = p.length / total;
                bool joint = placements.TryGetValue(i,out var blade) && !tip;
                float radius = size * Mathf.Lerp(.00168f,.00055f,fraction) *
                    Mathf.Clamp01(.1f + Mathf.Min(total-p.length, distance-p.length) / .012f);
                float juvenile = Mathf.Max(1-(distance-p.length)*16, fraction*fraction);
                var tint = Color.Lerp(Color.Lerp(Wood,Sap,Mathf.Clamp01(fraction*1.45f+1-size)),Bud,juvenile);
                radius *= .96f + .09f * Sample(i,12);
                if (i==0 && size>.9f)
                {
                    // The root emerges from the scan instead of exposing an open tube end.
                    previous = Ring(p.position - dir*.004f - p.normal*.004f,p.normal,side,
                        radius*1.4f,Wood*.48f,-.006f,Sides,-1);
                    previous = Ring(p.position - dir*.0026f - p.normal*.0009f,
                        (dir+p.normal*.58f).normalized,side,radius*1.17f,Wood*.74f,-.003f,Sides,previous);
                }
                if (joint && p.length-path[i-1].length > radius*1.2f)
                {
                    // Small woody collar at each node.
                    previous = Ring(p.position - dir * radius, dir, side, radius*1.11f, tint*.65f, p.length-radius, Sides,previous);
                    radius *= 1.21f;
                }
                previous = Ring(p.position,dir,side,radius,tint,p.length,Sides,previous);
                if (tip) break;
                if (joint)
                {
                    float t = Mathf.SmoothStep(0,1,(seconds - p.length/speed - .09f)/(.54f + .25f*Sample(blade.index,11)));
                    if (t > .005f) Leaf(p,dir,side,blade.index,t,fraction,blade.side);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetUVs(0,uv); mesh.SetTangents(tangents); mesh.SetTriangles(triangles, 0);
        }
    }
}
