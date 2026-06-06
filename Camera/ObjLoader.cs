using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Camera
{
    static class ObjLoader
    {
        public struct Triangle
        {
            public Node A, B, C;
        }

        public static List<Triangle> Load(string path)
        {
            var positions = new List<Vector>();
            var normals   = new List<Vector>();
            var faces     = new List<(int vi, int ni)[]>();

            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.Trim();
                if      (line.StartsWith("vn ")) normals.Add(ParseVec(line));
                else if (line.StartsWith("v "))  positions.Add(ParseVec(line));
                else if (line.StartsWith("f "))
                {
                    var parts = line.Substring(2)
                        .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 3) continue;
                    var poly = new (int vi, int ni)[parts.Length];
                    for (int i = 0; i < parts.Length; i++)
                        poly[i] = ParseFaceToken(parts[i]);
                    faces.Add(poly);
                }
            }

            // 1. pozíciók normalizálása [-1..1]^3-ra
            NormalizePositions(positions);

            // 2. vertex welding — azonos pozíciójú csúcsok összeolvasztása
            //    weldMap[régi index] = új (welded) index
            int[] weldMap = WeldVertices(positions, out var weldedPos);

            // face-ek átírása az összevont indexekre
            for (int f = 0; f < faces.Count; f++)
            {
                var poly = faces[f];
                for (int k = 0; k < poly.Length; k++)
                    poly[k] = (weldMap[poly[k].vi], poly[k].ni);
                faces[f] = poly;
            }

            // 3. pozíciónként átlagolt normál számítása
            int N = weldedPos.Count;
            var normalSum   = new Vector[N];
            var normalCount = new int[N];
            for (int i = 0; i < N; i++) normalSum[i] = new Vector(0, 0, 0);

            foreach (var poly in faces)
                foreach (var (vi, ni) in poly)
                    if (ni >= 0 && ni < normals.Count)
                    {
                        normalSum[vi]    = normalSum[vi] + normals[ni];
                        normalCount[vi] += 1;
                    }

            // ha nincs normál az OBJ-ban → face-normálok átlagolása
            bool hasNormals = normals.Count > 0;
            if (!hasNormals)
                ComputeFaceNormals(faces, weldedPos, normalSum, normalCount);

            var smoothNormals = new Vector[N];
            for (int i = 0; i < N; i++)
                smoothNormals[i] = (normalCount[i] > 0)
                    ? Vector.Normalize(normalSum[i])
                    : new Vector(0, 1, 0);

            // 4. triangles összerakása
            var triangles = new List<Triangle>();
            foreach (var poly in faces)
            {
                // degenerált lapok szűrése
                if (IsDegenerateOrDuplicate(poly)) continue;

                for (int i = 1; i < poly.Length - 1; i++)
                {
                    int ia = poly[0].vi, ib = poly[i].vi, ic = poly[i + 1].vi;
                    if (ia == ib || ib == ic || ia == ic) continue;
                    triangles.Add(new Triangle
                    {
                        A = new Node(weldedPos[ia]) { Normal = smoothNormals[ia] },
                        B = new Node(weldedPos[ib]) { Normal = smoothNormals[ib] },
                        C = new Node(weldedPos[ic]) { Normal = smoothNormals[ic] },
                    });
                }
            }

            return triangles;
        }

        // -------------------------------------------------------------------
        // Vertex welding: rácsra kerekítve hash-alapú összevonás
        // eps: welding tolerancia (normalizált [-1..1] térben)

        private static int[] WeldVertices(List<Vector> positions,
                                           out List<Vector> welded,
                                           double eps = 1e-5)
        {
            welded = new List<Vector>();
            var map    = new int[positions.Count];
            var lookup = new Dictionary<(long, long, long), int>();

            double inv = 1.0 / eps;
            for (int i = 0; i < positions.Count; i++)
            {
                var p = positions[i];
                var key = (
                    (long)Math.Round(p.X * inv),
                    (long)Math.Round(p.Y * inv),
                    (long)Math.Round(p.Z * inv));

                if (!lookup.TryGetValue(key, out int idx))
                {
                    idx = welded.Count;
                    welded.Add(p);
                    lookup[key] = idx;
                }
                map[i] = idx;
            }
            return map;
        }

        private static void ComputeFaceNormals(List<(int vi, int ni)[]> faces,
            List<Vector> pos, Vector[] normalSum, int[] normalCount)
        {
            foreach (var poly in faces)
            {
                if (poly.Length < 3) continue;
                Vector a = pos[poly[0].vi];
                Vector b = pos[poly[1].vi];
                Vector c = pos[poly[2].vi];
                Vector fn = Vector.Normalize((b - a) % (c - a));   // % = cross
                foreach (var (vi, _) in poly)
                {
                    normalSum[vi]    = normalSum[vi] + fn;
                    normalCount[vi] += 1;
                }
            }
        }

        private static bool IsDegenerateOrDuplicate((int vi, int ni)[] poly)
        {
            for (int i = 0; i < poly.Length; i++)
                for (int j = i + 1; j < poly.Length; j++)
                    if (poly[i].vi == poly[j].vi) return true;
            return false;
        }

        // -------------------------------------------------------------------

        private static (int vi, int ni) ParseFaceToken(string token)
        {
            var parts = token.Split('/');
            int vi = int.Parse(parts[0]) - 1;
            int ni = -1;
            if (parts.Length == 3 && parts[2].Length > 0)
                ni = int.Parse(parts[2]) - 1;
            else if (parts.Length == 2 && parts[1].Length > 0)
                ni = int.Parse(parts[1]) - 1;
            return (vi, ni);
        }

        private static Vector ParseVec(string line)
        {
            var p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return new Vector(
                double.Parse(p[1], CultureInfo.InvariantCulture),
                double.Parse(p[2], CultureInfo.InvariantCulture),
                double.Parse(p[3], CultureInfo.InvariantCulture));
        }

        private static void NormalizePositions(List<Vector> pts)
        {
            if (pts.Count == 0) return;
            double minX =  1e9, minY =  1e9, minZ =  1e9;
            double maxX = -1e9, maxY = -1e9, maxZ = -1e9;
            foreach (var p in pts)
            {
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
                minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
            }
            double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2, cz = (minZ + maxZ) / 2;
            double range = Math.Max(Math.Max(maxX - minX, maxY - minY), maxZ - minZ);
            double s = (range > 1e-9) ? 2.0 / range : 1.0;
            for (int i = 0; i < pts.Count; i++)
                pts[i] = new Vector((pts[i].X - cx) * s,
                                    (pts[i].Y - cy) * s,
                                    (pts[i].Z - cz) * s);
        }
    }
}
