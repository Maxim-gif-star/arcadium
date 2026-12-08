using UnityEngine;

namespace Arcadium
{
    /// <summary>
    /// Procedural 3D Ezhidze curl ball (RMB toggle). Dense needle quills + face + harness + cyan cuff.
    /// Matches media/art/v2/characters/ezhidze-curl-ball*.png. Stamp: curl-cam-mesh-v23
    /// </summary>
    public class EzhidzeCurlBall : MonoBehaviour
    {
        public const string MeshStamp = "curl-cam-mesh-v23";

        public float radius = 0.55f;
        public float spinSpeed = 220f;

        static readonly Color QuillDark = new Color(0.16f, 0.1f, 0.06f);
        static readonly Color QuillMid = new Color(0.32f, 0.2f, 0.11f);
        static readonly Color QuillTip = new Color(0.86f, 0.76f, 0.58f);
        static readonly Color Belly = new Color(0.84f, 0.7f, 0.52f);
        static readonly Color BellyShade = new Color(0.68f, 0.54f, 0.38f);
        static readonly Color Nose = new Color(0.06f, 0.04f, 0.03f);
        static readonly Color Eye = new Color(0.04f, 0.03f, 0.03f);
        static readonly Color Scar = new Color(0.72f, 0.18f, 0.16f);
        static readonly Color Strap = new Color(0.1f, 0.1f, 0.12f);
        static readonly Color Pouch = new Color(0.08f, 0.09f, 0.1f);
        static readonly Color BraceCyan = new Color(0.15f, 0.95f, 0.95f);

        Transform _visual;
        Transform _spinRoot;
        Vector3 _lastPos;
        bool _built;
        string _builtStamp;

        public static EzhidzeCurlBall Ensure(Transform playerRoot)
        {
            var existing = playerRoot.Find("EzhidzeCurlBall");
            if (existing != null)
            {
                var c = existing.GetComponent<EzhidzeCurlBall>();
                if (c != null)
                {
                    if (!c._built || c._builtStamp != MeshStamp) c.Rebuild();
                    return c;
                }
            }

            var go = new GameObject("EzhidzeCurlBall");
            go.transform.SetParent(playerRoot, false);
            // Sit near CharacterController center so 3rd-person frames over the ball.
            go.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var ball = go.AddComponent<EzhidzeCurlBall>();
            ball.Build();
            go.SetActive(false);
            return ball;
        }

        public void Rebuild()
        {
            _built = false;
            _builtStamp = null;
            Build();
        }

        public void Build()
        {
            if (_built && _builtStamp == MeshStamp) return;
            _built = true;
            _builtStamp = MeshStamp;

            for (int i = transform.childCount - 1; i >= 0; i--)
                Object.Destroy(transform.GetChild(i).gameObject);

            var matCore = ArcFx.Lit(QuillMid, 0.4f, 0.04f);
            var matQuill = ArcFx.Lit(QuillDark, 0.35f, 0.06f);
            var matTip = ArcFx.Lit(QuillTip, 0.3f, 0.08f);
            var matBelly = ArcFx.Lit(Belly, 0.38f, 0.02f);
            var matBellyShade = ArcFx.Lit(BellyShade, 0.38f, 0.02f);
            var matNose = ArcFx.Lit(Nose, 0.45f, 0f);
            var matEye = ArcFx.Lit(Eye, 0.25f, 0.04f);
            var matScar = ArcFx.Lit(Scar, 0.35f, 0.02f);
            var matStrap = ArcFx.Lit(Strap, 0.5f, 0.08f);
            var matPouch = ArcFx.Lit(Pouch, 0.45f, 0.06f);
            var matBrace = ArcFx.Glow(BraceCyan);

            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            _spinRoot = new GameObject("SpinRoot").transform;
            _spinRoot.SetParent(_visual, false);

            BuildFacetedCore(_spinRoot, matCore);
            BuildFace(_spinRoot, matBelly, matBellyShade, matNose, matEye, matScar);
            BuildPaws(_spinRoot, matBellyShade);
            BuildHarness(_spinRoot, matStrap, matPouch);
            BuildFacetedQuills(_spinRoot, matQuill, matTip);
            BuildBracelet(_spinRoot, matStrap, matBrace);

            _lastPos = transform.position;
        }

        void BuildFacetedCore(Transform parent, Material mat)
        {
            var go = new GameObject("FacetCore", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = MakeFlatIcoSphere(radius * 0.9f, 1);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        void BuildFace(Transform parent, Material belly, Material shade, Material nose, Material eye, Material scar)
        {
            // Cream face patch on the forward hemisphere (matches front/side refs).
            ArcFx.Prim(PrimitiveType.Sphere, "BellyPatch", parent,
                new Vector3(0f, -radius * 0.05f, radius * 0.48f), Vector3.zero,
                new Vector3(radius * 1.15f, radius * 0.95f, radius * 0.78f), belly);

            ArcFx.Prim(PrimitiveType.Sphere, "CheekL", parent,
                new Vector3(-radius * 0.3f, -radius * 0.02f, radius * 0.72f), Vector3.zero,
                Vector3.one * (radius * 0.36f), shade);
            ArcFx.Prim(PrimitiveType.Sphere, "CheekR", parent,
                new Vector3(radius * 0.3f, -radius * 0.02f, radius * 0.72f), Vector3.zero,
                Vector3.one * (radius * 0.36f), shade);

            ArcFx.Prim(PrimitiveType.Sphere, "Snout", parent,
                new Vector3(0f, -radius * 0.06f, radius * 0.92f), Vector3.zero,
                new Vector3(radius * 0.34f, radius * 0.26f, radius * 0.42f), belly);
            ArcFx.Prim(PrimitiveType.Sphere, "Nose", parent,
                new Vector3(0f, -radius * 0.01f, radius * 1.12f), Vector3.zero,
                Vector3.one * (radius * 0.12f), nose);

            ArcFx.Prim(PrimitiveType.Sphere, "EyeL", parent,
                new Vector3(-radius * 0.2f, radius * 0.1f, radius * 0.9f), Vector3.zero,
                Vector3.one * (radius * 0.085f), eye);
            ArcFx.Prim(PrimitiveType.Sphere, "EyeR", parent,
                new Vector3(radius * 0.2f, radius * 0.1f, radius * 0.9f), Vector3.zero,
                Vector3.one * (radius * 0.085f), eye);

            // Red cheek scars (three short marks under each eye).
            for (int i = 0; i < 3; i++)
            {
                float y = radius * (0.02f - i * 0.045f);
                ArcFx.Prim(PrimitiveType.Cube, "ScarL" + i, parent,
                    new Vector3(-radius * 0.28f, y, radius * 0.88f), new Vector3(0f, 0f, 28f - i * 4f),
                    new Vector3(radius * 0.14f, radius * 0.018f, radius * 0.02f), scar);
                ArcFx.Prim(PrimitiveType.Cube, "ScarR" + i, parent,
                    new Vector3(radius * 0.28f, y, radius * 0.88f), new Vector3(0f, 0f, -28f + i * 4f),
                    new Vector3(radius * 0.14f, radius * 0.018f, radius * 0.02f), scar);
            }

            // Small rounded ears tucked at the top of the face cone.
            ArcFx.Prim(PrimitiveType.Sphere, "EarL", parent,
                new Vector3(-radius * 0.38f, radius * 0.42f, radius * 0.55f), Vector3.zero,
                new Vector3(radius * 0.2f, radius * 0.24f, radius * 0.14f), shade);
            ArcFx.Prim(PrimitiveType.Sphere, "EarR", parent,
                new Vector3(radius * 0.38f, radius * 0.42f, radius * 0.55f), Vector3.zero,
                new Vector3(radius * 0.2f, radius * 0.24f, radius * 0.14f), shade);
        }

        void BuildPaws(Transform parent, Material fur)
        {
            // Tucked front paws under the chin (front ref).
            ArcFx.Prim(PrimitiveType.Sphere, "PawL", parent,
                new Vector3(-radius * 0.22f, -radius * 0.28f, radius * 0.7f), new Vector3(20f, 0f, 15f),
                new Vector3(radius * 0.28f, radius * 0.18f, radius * 0.32f), fur);
            ArcFx.Prim(PrimitiveType.Sphere, "PawR", parent,
                new Vector3(radius * 0.22f, -radius * 0.28f, radius * 0.7f), new Vector3(20f, 0f, -15f),
                new Vector3(radius * 0.28f, radius * 0.18f, radius * 0.32f), fur);
        }

        void BuildHarness(Transform parent, Material strapMat, Material pouchMat)
        {
            // Shoulder straps wrapping the ball sides.
            ArcFx.Prim(PrimitiveType.Cube, "StrapL", parent,
                new Vector3(-radius * 0.55f, radius * 0.05f, radius * 0.15f), new Vector3(0f, 18f, 55f),
                new Vector3(radius * 0.12f, radius * 0.85f, radius * 0.08f), strapMat);
            ArcFx.Prim(PrimitiveType.Cube, "StrapR", parent,
                new Vector3(radius * 0.55f, radius * 0.05f, radius * 0.15f), new Vector3(0f, -18f, -55f),
                new Vector3(radius * 0.12f, radius * 0.85f, radius * 0.08f), strapMat);

            ArcFx.Prim(PrimitiveType.Cube, "ChestBand", parent,
                new Vector3(0f, -radius * 0.15f, radius * 0.35f), Vector3.zero,
                new Vector3(radius * 1.05f, radius * 0.1f, radius * 0.12f), strapMat);

            // Side pouches.
            ArcFx.Prim(PrimitiveType.Cube, "PouchL", parent,
                new Vector3(-radius * 0.72f, -radius * 0.05f, radius * 0.05f), new Vector3(0f, 25f, 0f),
                new Vector3(radius * 0.28f, radius * 0.34f, radius * 0.2f), pouchMat);
            ArcFx.Prim(PrimitiveType.Cube, "PouchR", parent,
                new Vector3(radius * 0.72f, -radius * 0.05f, radius * 0.05f), new Vector3(0f, -25f, 0f),
                new Vector3(radius * 0.28f, radius * 0.34f, radius * 0.2f), pouchMat);
        }

        void BuildFacetedQuills(Transform parent, Material quillMat, Material tipMat)
        {
            // Dense needle quills (cylinders) — jagged silhouette like the art, not a smooth blob.
            int rings = 9;
            for (int r = 0; r < rings; r++)
            {
                float elev = Mathf.Lerp(-70f, 88f, r / (float)(rings - 1));
                int count = 10 + r * 3;
                for (int i = 0; i < count; i++)
                {
                    float az = (i + (r % 2) * 0.5f) / count * 360f;
                    float faceGap = Mathf.Abs(Mathf.DeltaAngle(az, 0f));
                    // Keep face / belly / paws clear on the front-lower cone.
                    if (elev < 35f && faceGap < 52f) continue;
                    // Slight gap around pouch sides so harness reads.
                    if (elev > -20f && elev < 25f && faceGap > 70f && faceGap < 110f && (i % 4) == 0)
                        continue;

                    Quaternion rot = Quaternion.Euler(elev, az, 0f);
                    Vector3 dir = rot * Vector3.forward;
                    float len = 0.18f + (i % 5) * 0.022f + (r % 3) * 0.016f;
                    float w = 0.028f + (i % 3) * 0.006f;

                    var spike = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    spike.name = "Quill";
                    Object.Destroy(spike.GetComponent<Collider>());
                    spike.transform.SetParent(parent, false);
                    spike.transform.localPosition = dir * (radius * 0.78f + len * 0.45f);
                    spike.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                    // Unity cylinder height is 2 units → scale.y = half length.
                    spike.transform.localScale = new Vector3(w, len * 0.5f, w);
                    spike.GetComponent<MeshRenderer>().sharedMaterial = quillMat;

                    var tip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tip.name = "QuillTip";
                    Object.Destroy(tip.GetComponent<Collider>());
                    tip.transform.SetParent(parent, false);
                    tip.transform.localPosition = dir * (radius * 0.78f + len * 0.95f);
                    tip.transform.rotation = spike.transform.rotation;
                    tip.transform.localScale = new Vector3(w * 0.55f, len * 0.16f, w * 0.55f);
                    tip.GetComponent<MeshRenderer>().sharedMaterial = tipMat;
                }
            }
        }

        void BuildBracelet(Transform parent, Material strapMat, Material cyanMat)
        {
            var band = new GameObject("Bracelet").transform;
            band.SetParent(parent, false);
            // Right wrist near tucked paw (front ref cyan cuff).
            band.localPosition = new Vector3(radius * 0.42f, -radius * 0.32f, radius * 0.62f);
            band.localRotation = Quaternion.Euler(15f, -25f, 65f);

            ArcFx.Prim(PrimitiveType.Cylinder, "Strap", band, Vector3.zero, new Vector3(90f, 0f, 0f),
                new Vector3(radius * 0.26f, radius * 0.07f, radius * 0.26f), strapMat);

            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * radius * 0.09f;
                ArcFx.Prim(PrimitiveType.Cube, "CyanSeg" + i, band, new Vector3(x, 0f, radius * 0.11f),
                    Vector3.zero, new Vector3(radius * 0.07f, radius * 0.12f, radius * 0.05f), cyanMat);
            }

            var lightGo = new GameObject("BraceLight");
            lightGo.transform.SetParent(band, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, radius * 0.18f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = BraceCyan;
            l.intensity = 1.6f;
            l.range = 2.2f;
            l.shadows = LightShadows.None;
        }

        /// <summary>Low-poly sphere with duplicated verts so faces stay flat/faceted.</summary>
        static Mesh MakeFlatIcoSphere(float radius, int subdivisions)
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a.normalized * radius);
                verts.Add(b.normalized * radius);
                verts.Add(c.normalized * radius);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            Vector3 n = Vector3.up, s = Vector3.down;
            Vector3 e0 = new Vector3(1, 0, 0), e1 = new Vector3(0, 0, 1), e2 = new Vector3(-1, 0, 0), e3 = new Vector3(0, 0, -1);
            AddTri(n, e0, e1); AddTri(n, e1, e2); AddTri(n, e2, e3); AddTri(n, e3, e0);
            AddTri(s, e1, e0); AddTri(s, e2, e1); AddTri(s, e3, e2); AddTri(s, e0, e3);

            for (int sdiv = 0; sdiv < subdivisions; sdiv++)
            {
                var nextV = new System.Collections.Generic.List<Vector3>();
                var nextT = new System.Collections.Generic.List<int>();
                for (int t = 0; t < tris.Count; t += 3)
                {
                    Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                    Vector3 ab = ((a + b) * 0.5f).normalized * radius;
                    Vector3 bc = ((b + c) * 0.5f).normalized * radius;
                    Vector3 ca = ((c + a) * 0.5f).normalized * radius;
                    void Push(Vector3 x, Vector3 y, Vector3 z)
                    {
                        int i = nextV.Count;
                        nextV.Add(x); nextV.Add(y); nextV.Add(z);
                        nextT.Add(i); nextT.Add(i + 1); nextT.Add(i + 2);
                    }
                    Push(a, ab, ca); Push(b, bc, ab); Push(c, ca, bc); Push(ab, bc, ca);
                }
                verts = nextV;
                tris = nextT;
            }

            var flatV = new Vector3[tris.Count];
            var flatN = new Vector3[tris.Count];
            var flatT = new int[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                Vector3 nrm = Vector3.Cross(b - a, c - a).normalized;
                flatV[i] = a; flatV[i + 1] = b; flatV[i + 2] = c;
                flatN[i] = nrm; flatN[i + 1] = nrm; flatN[i + 2] = nrm;
                flatT[i] = i; flatT[i + 1] = i + 1; flatT[i + 2] = i + 2;
            }

            var mesh = new Mesh { name = "FlatIcoCurl" };
            mesh.vertices = flatV;
            mesh.normals = flatN;
            mesh.triangles = flatT;
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Show(bool on)
        {
            if (!_built || _builtStamp != MeshStamp) Rebuild();
            gameObject.SetActive(on);
            if (on)
            {
                _lastPos = transform.position;
                if (_spinRoot != null) _spinRoot.localScale = Vector3.one;
            }
        }

        void LateUpdate()
        {
            if (!gameObject.activeInHierarchy || _spinRoot == null) return;
            Vector3 delta = transform.position - _lastPos;
            _lastPos = transform.position;
            Vector3 planar = new Vector3(delta.x, 0f, delta.z);
            float dist = planar.magnitude;
            if (dist <= 0.00004f) return;
            Vector3 axis = Vector3.Cross(Vector3.up, planar.normalized);
            if (axis.sqrMagnitude > 0.0001f)
                _spinRoot.Rotate(axis.normalized, dist * spinSpeed, Space.World);
        }
    }
}
