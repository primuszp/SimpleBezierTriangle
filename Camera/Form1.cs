using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenTK.Graphics.OpenGL;
using OpenTK.Windowing.Common;
using OpenTK.GLControl;

namespace Camera
{
    public partial class Form1 : Form
    {
        // --- Bezier kontrollpontok (10 db: 6 él + 3 sarok + 1 belső) ---
        private Vector b300, b030, b003;
        private Vector b210, b120, b021, b012, b102, b201;
        private Vector b111;

        // --- Bemeneti háromszög lista ---
        private List<ObjLoader.Triangle> inputTriangles = new List<ObjLoader.Triangle>();
        private string modelName = "Kocka";

        // --- Kocka csúcsai és háromszögei ---
        private Node[] cubeNodes;
        private int[,] cubeTriangles;

        // --- Subdivíziós eredmény ---
        private List<Node> nodes = new List<Node>();

        // --- Kamera ---
        private float zoom = 5f;
        private float rotx = 25f;
        private float roty = 30f;
        private float tx   = 0f;
        private float ty   = 0f;
        private int lastx  = 0;
        private int lasty  = 0;

        // --- LOD ---
        private int lod = 3;

        // --- Megjelenítési kapcsolók ---
        private bool showNormals = false;

        // -----------------------------------------------------------------------

        public Form1()
        {
            glControl = new GLControl(new GLControlSettings
            {
                Profile = ContextProfile.Compatability
            });

            InitializeComponent();

            this.KeyPreview = true;
            this.KeyPress        += HandleKeyPress;
            glControl.KeyPress   += HandleKeyPress;

            glControl.Load       += GlControl_Load;
            glControl.Paint      += GlControl_Paint;
            glControl.Resize     += GlControl_Resize;
            glControl.MouseMove  += GlControl_MouseMove;
            glControl.MouseWheel += GlControl_MouseWheel;

            SetUp();
        }

        // -----------------------------------------------------------------------
        // Kocka definíció + normálok = gömb irányba
        // -----------------------------------------------------------------------

        private void SetUp()
        {
            LoadCube();
        }

        private void LoadCube()
        {
            double[] xs = { -1,  1,  1, -1, -1,  1,  1, -1 };
            double[] ys = { -1, -1,  1,  1, -1, -1,  1,  1 };
            double[] zs = { -1, -1, -1, -1,  1,  1,  1,  1 };

            cubeNodes = new Node[8];
            for (int i = 0; i < 8; i++)
            {
                cubeNodes[i] = new Node(xs[i], ys[i], zs[i]);
                cubeNodes[i].Normal = Vector.Normalize(new Vector(xs[i], ys[i], zs[i]));
            }

            cubeTriangles = new int[,]
            {
                { 0, 3, 2 }, { 0, 2, 1 },
                { 4, 5, 6 }, { 4, 6, 7 },
                { 0, 1, 5 }, { 0, 5, 4 },
                { 2, 3, 7 }, { 2, 7, 6 },
                { 0, 4, 7 }, { 0, 7, 3 },
                { 1, 2, 6 }, { 1, 6, 5 },
            };

            inputTriangles.Clear();
            for (int t = 0; t < 12; t++)
                inputTriangles.Add(new ObjLoader.Triangle
                {
                    A = cubeNodes[cubeTriangles[t, 0]],
                    B = cubeNodes[cubeTriangles[t, 1]],
                    C = cubeNodes[cubeTriangles[t, 2]],
                });

            modelName = "Kocka";
            Rebuild();
        }

        private void LoadModel(string path, string name)
        {
            try
            {
                inputTriangles = ObjLoader.Load(path);
                modelName = name;
                Rebuild();
                glControl.Invalidate();
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show(
                    $"Betöltési hiba: {ex.Message}", "Hiba");
            }
        }

        private void Rebuild()
        {
            nodes.Clear();
            foreach (var t in inputTriangles)
                Subdivision(t.A, t.B, t.C, lod);
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            int inTri  = inputTriangles.Count;
            int outTri = nodes.Count / 3;
            this.Text = $"PN Triangle  |  {modelName}  |  LOD {lod}  |  {inTri} → {outTri} háromszög  |  1=Kocka  2=Suzanne  3=Bunny  +/-=LOD  N=normálok";
        }

        // -----------------------------------------------------------------------
        // PN háromszög kontrollpont-számítás
        // -----------------------------------------------------------------------

        private void ControlPointsCalculation(Node p1, Node p2, Node p3)
        {
            b300 = p1.Vertex;
            b030 = p2.Vertex;
            b003 = p3.Vertex;

            double w12 = (p2.Vertex - p1.Vertex) * p1.Normal;
            double w21 = (p1.Vertex - p2.Vertex) * p2.Normal;
            double w23 = (p3.Vertex - p2.Vertex) * p2.Normal;
            double w32 = (p2.Vertex - p3.Vertex) * p3.Normal;
            double w31 = (p1.Vertex - p3.Vertex) * p3.Normal;
            double w13 = (p3.Vertex - p1.Vertex) * p1.Normal;

            b210 = (2.0 * p1.Vertex + p2.Vertex - w12 * p1.Normal) / 3.0;
            b120 = (2.0 * p2.Vertex + p1.Vertex - w21 * p2.Normal) / 3.0;
            b021 = (2.0 * p2.Vertex + p3.Vertex - w23 * p2.Normal) / 3.0;
            b012 = (2.0 * p3.Vertex + p2.Vertex - w32 * p3.Normal) / 3.0;
            b102 = (2.0 * p3.Vertex + p1.Vertex - w31 * p3.Normal) / 3.0;
            b201 = (2.0 * p1.Vertex + p3.Vertex - w13 * p1.Normal) / 3.0;

            // b111 középső kontrollpont (Vlachos 2001)
            Vector E = (b210 + b120 + b021 + b012 + b102 + b201) * 0.25;
            Vector V = (p1.Vertex + p2.Vertex + p3.Vertex) * (1.0 / 6.0);
            b111 = E - V;
        }

        // Köbös Bezier háromszög kiértékelése baricentrikus koordinátákban
        private Vector EvaluatePosition(double u, double v, double w)
        {
            double u2 = u * u, v2 = v * v, w2 = w * w;
            double u3 = u2 * u, v3 = v2 * v, w3 = w2 * w;

            return b300 * w3 + b030 * u3 + b003 * v3
                 + b210 * (3 * w2 * u) + b120 * (3 * w * u2)
                 + b201 * (3 * w2 * v) + b021 * (3 * u2 * v)
                 + b102 * (3 * w * v2) + b012 * (3 * u * v2)
                 + b111 * (6 * w * u * v);
        }

        // Kvadratikus normálinterpoláció (Vlachos 2001)
        // n_ij = normalize(Ni + Nj - 2*(d·(Ni+Nj))/(d·d) * d)
        private static Vector QuadraticNormal(Node pi, Node pj)
        {
            Vector d = pj.Vertex - pi.Vertex;
            double dDotD = d * d;
            if (dDotD < 1e-12) return Vector.Normalize(pi.Normal + pj.Normal);
            double v = 2.0 * (d * (pi.Normal + pj.Normal)) / dDotD;
            return Vector.Normalize(pi.Normal + pj.Normal - v * d);
        }

        // Kvadratikus normálmező kiértékelése
        private static Vector EvaluateNormal(
            double u, double v, double w,
            Vector n200, Vector n020, Vector n002,
            Vector n110, Vector n011, Vector n101)
        {
            return Vector.Normalize(
                n200 * (w * w) + n020 * (u * u) + n002 * (v * v) +
                n110 * (w * u) + n011 * (u * v) + n101 * (w * v));
        }

        // -----------------------------------------------------------------------
        // Direkt PN-kiértékelés egyenletes paraméteres rácson
        // (ez adja a helyes felületet — rekurzív PN illesztés helyett)
        // -----------------------------------------------------------------------

        private void Subdivision(Node p1, Node p2, Node p3, int lod)
        {
            ControlPointsCalculation(p1, p2, p3);

            Vector n200 = p1.Normal, n020 = p2.Normal, n002 = p3.Normal;
            Vector n110 = QuadraticNormal(p1, p2);
            Vector n011 = QuadraticNormal(p2, p3);
            Vector n101 = QuadraticNormal(p3, p1);

            int steps = 1 << lod;   // 2^lod felosztás élenként

            // rácspontok előszámítása
            Node[,] verts = new Node[steps + 1, steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                for (int j = 0; j <= steps - i; j++)
                {
                    double u = (double)i / steps;
                    double v = (double)j / steps;
                    double w = 1.0 - u - v;

                    Vector pos = EvaluatePosition(u, v, w);
                    Vector nor = EvaluateNormal(u, v, w,
                                     n200, n020, n002, n110, n011, n101);
                    verts[i, j] = new Node(pos) { Normal = nor };
                }
            }

            // háromszögek összerakása
            for (int i = 0; i < steps; i++)
            {
                for (int j = 0; j < steps - i; j++)
                {
                    nodes.Add(verts[i,     j    ]);
                    nodes.Add(verts[i + 1, j    ]);
                    nodes.Add(verts[i,     j + 1]);

                    if (i + j < steps - 1)
                    {
                        nodes.Add(verts[i + 1, j    ]);
                        nodes.Add(verts[i + 1, j + 1]);
                        nodes.Add(verts[i,     j + 1]);
                    }
                }
            }
        }

        // -----------------------------------------------------------------------
        // Billentyűkezelés  (+/-)
        // -----------------------------------------------------------------------

        private void HandleKeyPress(object sender, KeyPressEventArgs e)
        {
            ChangeLod(e.KeyChar);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Add || keyData == (Keys.Shift | Keys.Oemplus) || keyData == Keys.Oemplus)
                return ChangeLod('+');
            if (keyData == Keys.Subtract || keyData == Keys.OemMinus)
                return ChangeLod('-');
            if (keyData == Keys.N)
            {
                showNormals = !showNormals;
                glControl.Invalidate();
                return true;
            }
            if (keyData == Keys.D1) { LoadCube(); return true; }
            if (keyData == Keys.D2) { LoadModel("Models/Suzanne.obj", "Suzanne"); return true; }
            if (keyData == Keys.D3) { LoadModel("Models/bunny.obj",   "Bunny");   return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool ChangeLod(char key)
        {
            if ((key == '+' || key == '=') && lod < 7)
            {
                lod++;
                Rebuild();
                glControl.Invalidate();
                return true;
            }
            if (key == '-' && lod > 0)
            {
                lod--;
                Rebuild();
                glControl.Invalidate();
                return true;
            }
            return false;
        }

        // -----------------------------------------------------------------------
        // OpenGL
        // -----------------------------------------------------------------------

        private void GlControl_Load(object sender, EventArgs e)
        {
            glControl.MakeCurrent();
            GL.Enable(EnableCap.DepthTest);
            GL.ClearColor(0.08f, 0.08f, 0.12f, 1f);

            // Lighting
            GL.Enable(EnableCap.Lighting);
            GL.Enable(EnableCap.Light0);
            GL.Enable(EnableCap.ColorMaterial);
            GL.ColorMaterial(MaterialFace.FrontAndBack, ColorMaterialParameter.AmbientAndDiffuse);
            GL.ShadeModel(ShadingModel.Smooth);

            GL.Light(LightName.Light0, LightParameter.Position,  new float[] {  5f,  8f, 10f, 0f });
            GL.Light(LightName.Light0, LightParameter.Diffuse,   new float[] {  1f,  1f,  1f, 1f });
            GL.Light(LightName.Light0, LightParameter.Specular,  new float[] {  1f,  1f,  1f, 1f });
            GL.Light(LightName.Light0, LightParameter.Ambient,   new float[] { 0.15f, 0.15f, 0.2f, 1f });

            GL.Material(MaterialFace.FrontAndBack, MaterialParameter.Specular,  new float[] { 0.6f, 0.6f, 0.6f, 1f });
            GL.Material(MaterialFace.FrontAndBack, MaterialParameter.Shininess, new float[] { 48f });
        }

        private void GlControl_Paint(object sender, PaintEventArgs e)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            GL.LoadIdentity();

            GL.Translate(tx, ty, -zoom);
            GL.Rotate(rotx, 1f, 0f, 0f);
            GL.Rotate(roty, 0f, 1f, 0f);

            DrawGrid();
            DrawAxes();
            DrawShaded();
            DrawWireframe();
            if (showNormals) DrawNormals();

            glControl.SwapBuffers();
        }

        private void GlControl_Resize(object sender, EventArgs e)
        {
            glControl.MakeCurrent();
            int w = glControl.ClientSize.Width;
            int h = Math.Max(glControl.ClientSize.Height, 1);

            GL.Viewport(0, 0, w, h);
            GL.MatrixMode(MatrixMode.Projection);
            GL.LoadIdentity();
            SetPerspective(45f, (float)w / h, 0.1f, 100f);
            GL.MatrixMode(MatrixMode.Modelview);
        }

        // -----------------------------------------------------------------------
        // Rajzolás
        // -----------------------------------------------------------------------

        private void DrawGrid()
        {
            GL.Disable(EnableCap.Lighting);

            const float size  = 5f;
            const float y     = -1.6f;   // XZ sík a kocka alatt
            const float minor = 0.5f;

            GL.Begin(PrimitiveType.Lines);
            for (float i = -size; i <= size + 0.001f; i += minor)
            {
                bool major = Math.Abs(i % 1f) < 0.01f;
                if (major)
                    GL.Color3(0.28f, 0.28f, 0.36f);
                else
                    GL.Color3(0.14f, 0.14f, 0.18f);

                GL.Vertex3(i, y, -size); GL.Vertex3(i, y,  size);
                GL.Vertex3(-size, y, i); GL.Vertex3( size, y, i);
            }
            GL.End();

            // origó jelölő pont
            GL.PointSize(5f);
            GL.Color3(0.6f, 0.6f, 0.6f);
            GL.Begin(PrimitiveType.Points);
            GL.Vertex3(0f, y, 0f);
            GL.End();
            GL.PointSize(1f);

            GL.Enable(EnableCap.Lighting);
        }

        private void DrawAxes()
        {
            GL.Disable(EnableCap.Lighting);
            GL.LineWidth(2.5f);

            const float len      = 2.3f;
            const float arrowH   = 0.22f;
            const float arrowR   = 0.055f;

            // X – piros
            GL.Color3(1f, 0.22f, 0.22f);
            GL.Begin(PrimitiveType.Lines);
            GL.Vertex3(-len * 0.2f, 0, 0); GL.Vertex3(len, 0, 0);
            GL.End();
            DrawCone(len, 0, 0,  1, 0, 0,  arrowH, arrowR,  1f, 0.22f, 0.22f);

            // Y – zöld
            GL.Color3(0.22f, 1f, 0.22f);
            GL.Begin(PrimitiveType.Lines);
            GL.Vertex3(0, -len * 0.2f, 0); GL.Vertex3(0, len, 0);
            GL.End();
            DrawCone(0, len, 0,  0, 1, 0,  arrowH, arrowR,  0.22f, 1f, 0.22f);

            // Z – kék
            GL.Color3(0.3f, 0.5f, 1f);
            GL.Begin(PrimitiveType.Lines);
            GL.Vertex3(0, 0, -len * 0.2f); GL.Vertex3(0, 0, len);
            GL.End();
            DrawCone(0, 0, len,  0, 0, 1,  arrowH, arrowR,  0.3f, 0.5f, 1f);

            GL.LineWidth(1f);
            GL.Enable(EnableCap.Lighting);
        }

        private static void DrawCone(
            float tx, float ty, float tz,
            float dx, float dy, float dz,
            float height, float radius,
            float r, float g, float b)
        {
            // alaplap közepét kiszámítjuk
            float bx = tx - dx * height;
            float by = ty - dy * height;
            float bz = tz - dz * height;

            // két merőleges vektor az irányra
            float px, py, pz;
            if (Math.Abs(dx) < 0.9f) { px = 0;  py = dz; pz = -dy; }
            else                      { px = dy; py = -dx; pz = 0;  }
            float pl = (float)Math.Sqrt(px*px + py*py + pz*pz);
            px /= pl; py /= pl; pz /= pl;

            float qx = dy * pz - dz * py;
            float qy = dz * px - dx * pz;
            float qz = dx * py - dy * px;

            GL.Color3(r, g, b);
            const int seg = 14;

            // palást (tip → rim)
            GL.Begin(PrimitiveType.TriangleFan);
            GL.Vertex3(tx, ty, tz);
            for (int i = 0; i <= seg; i++)
            {
                double a = 2.0 * Math.PI * i / seg;
                float c = (float)Math.Cos(a) * radius;
                float s = (float)Math.Sin(a) * radius;
                GL.Vertex3(bx + c*px + s*qx,
                           by + c*py + s*qy,
                           bz + c*pz + s*qz);
            }
            GL.End();

            // alaplap
            GL.Begin(PrimitiveType.TriangleFan);
            GL.Vertex3(bx, by, bz);
            for (int i = seg; i >= 0; i--)
            {
                double a = 2.0 * Math.PI * i / seg;
                float c = (float)Math.Cos(a) * radius;
                float s = (float)Math.Sin(a) * radius;
                GL.Vertex3(bx + c*px + s*qx,
                           by + c*py + s*qy,
                           bz + c*pz + s*qz);
            }
            GL.End();
        }

        private void DrawShaded()
        {
            GL.Enable(EnableCap.Lighting);
            GL.Color3(0.3f, 0.6f, 1.0f);
            GL.Begin(PrimitiveType.Triangles);
            for (int i = 0; i < nodes.Count; i++)
            {
                Node n = nodes[i];
                GL.Normal3(n.Normal.X, n.Normal.Y, n.Normal.Z);
                GL.Vertex3(n.X, n.Y, n.Z);
            }
            GL.End();
        }

        private void DrawWireframe()
        {
            GL.Disable(EnableCap.Lighting);
            GL.Enable(EnableCap.PolygonOffsetLine);
            GL.PolygonOffset(-1f, -1f);

            GL.Color3(0.0f, 0.0f, 0.0f);
            GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Line);
            GL.Begin(PrimitiveType.Triangles);
            for (int i = 0; i < nodes.Count; i += 3)
            {
                GL.Vertex3(nodes[i    ].X, nodes[i    ].Y, nodes[i    ].Z);
                GL.Vertex3(nodes[i + 1].X, nodes[i + 1].Y, nodes[i + 1].Z);
                GL.Vertex3(nodes[i + 2].X, nodes[i + 2].Y, nodes[i + 2].Z);
            }
            GL.End();
            GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
            GL.Disable(EnableCap.PolygonOffsetLine);
            GL.Enable(EnableCap.Lighting);
        }

        private void DrawNormals()
        {
            GL.Disable(EnableCap.Lighting);
            const double len = 0.12;
            GL.Color3(0f, 1f, 0.3f);
            GL.Begin(PrimitiveType.Lines);
            for (int i = 0; i < nodes.Count; i++)
            {
                Node n = nodes[i];
                GL.Vertex3(n.X, n.Y, n.Z);
                GL.Vertex3(n.X + n.Normal.X * len,
                           n.Y + n.Normal.Y * len,
                           n.Z + n.Normal.Z * len);
            }
            GL.End();
            GL.Enable(EnableCap.Lighting);
        }

        // -----------------------------------------------------------------------
        // Kamera vezérlés
        // -----------------------------------------------------------------------

        private void GlControl_MouseMove(object sender, MouseEventArgs e)
        {
            int dx = e.X - lastx;
            int dy = e.Y - lasty;
            lastx = e.X;
            lasty = e.Y;

            if (e.Button == MouseButtons.Left)
            {
                rotx += 0.5f * dy;
                roty += 0.5f * dx;
                glControl.Invalidate();
            }
            else if (e.Button == MouseButtons.Right)
            {
                tx += 0.01f * dx;
                ty -= 0.01f * dy;
                glControl.Invalidate();
            }
            else if (e.Button == MouseButtons.Middle)
            {
                zoom -= 0.05f * dx;
                glControl.Invalidate();
            }
        }

        private void GlControl_MouseWheel(object sender, MouseEventArgs e)
        {
            zoom -= 0.005f * e.Delta;
            glControl.Invalidate();
        }

        private static void SetPerspective(float fovDeg, float aspect, float near, float far)
        {
            float fH = (float)(Math.Tan(fovDeg * Math.PI / 360.0) * near);
            float fW = fH * aspect;
            GL.Frustum(-fW, fW, -fH, fH, near, far);
        }
    }
}
