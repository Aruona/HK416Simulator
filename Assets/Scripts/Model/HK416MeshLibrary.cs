using System.Collections.Generic;
using UnityEngine;

namespace HK416Simulator.Model
{
    /// <summary>
    /// High-detail procedural 3D mesh builders for HK416A5 components: beveled CNC receivers,
    /// MIL-STD-1913 Picatinny rails, quad-rail handguard, stepped cold-hammer barrel, 7-lug bolt head,
    /// curved STANAG mag, 5.56x45mm NATO cartridge, helical springs, and SOCOM556 suppressor.
    /// </summary>
    public static class HK416MeshLibrary
    {
        public static Mesh CreateBeveledBox(float w, float h, float d, float bevel)
        {
            float hw = w * 0.5f;
            float hh = h * 0.5f;
            float hd = d * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(hw, Mathf.Min(hh, hd)) * 0.35f);

            // Build as extruded chamfered octagon profile in XY along Z
            Vector2[] profile =
            {
                new Vector2(-hw + b, -hh),
                new Vector2( hw - b, -hh),
                new Vector2( hw,     -hh + b),
                new Vector2( hw,      hh - b),
                new Vector2( hw - b,  hh),
                new Vector2(-hw + b,  hh),
                new Vector2(-hw,      hh - b),
                new Vector2(-hw,     -hh + b)
            };
            return CreateExtrudedProfile(profile, d, false);
        }

        public static Mesh CreateExtrudedProfile(Vector2[] profile, float depth, bool smoothSides = false)
        {
            int n = profile.Length;
            float hz = depth * 0.5f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Compute centroid for fan triangulation (works cleanly for convex & star-convex profiles)
            Vector2 center = Vector2.zero;
            Vector2 minP = profile[0], maxP = profile[0];
            for (int i = 0; i < n; i++)
            {
                center += profile[i];
                minP = Vector2.Min(minP, profile[i]);
                maxP = Vector2.Max(maxP, profile[i]);
            }
            center /= n;
            Vector2 span = Vector2.Max(maxP - minP, new Vector2(0.001f, 0.001f));

            // Ensure CCW winding in XY
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = profile[i];
                Vector2 b = profile[(i + 1) % n];
                area += a.x * b.y - b.x * a.y;
            }
            Vector2[] pts = (Vector2[])profile.Clone();
            if (area < 0f) System.Array.Reverse(pts);

            // Front cap (-Z) and Back cap (+Z)
            int frontCenterIdx = verts.Count;
            verts.Add(new Vector3(center.x, center.y, -hz));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(pts[i].x, pts[i].y, -hz));
                uvs.Add((pts[i] - minP) / span);
            }
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                tris.Add(frontCenterIdx);
                tris.Add(frontCenterIdx + 1 + i);
                tris.Add(frontCenterIdx + 1 + next);
            }

            int backCenterIdx = verts.Count;
            verts.Add(new Vector3(center.x, center.y, hz));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(pts[i].x, pts[i].y, hz));
                uvs.Add((pts[i] - minP) / span);
            }
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                tris.Add(backCenterIdx);
                tris.Add(backCenterIdx + 1 + next);
                tris.Add(backCenterIdx + 1 + i);
            }

            // Side quads (flat-shaded per edge unless smoothSides requested)
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Vector2 p0 = pts[i];
                Vector2 p1 = pts[next];
                float u0 = (float)i / n;
                float u1 = (float)(i + 1) / n;

                int s = verts.Count;
                verts.Add(new Vector3(p0.x, p0.y, -hz));
                verts.Add(new Vector3(p0.x, p0.y,  hz));
                verts.Add(new Vector3(p1.x, p1.y,  hz));
                verts.Add(new Vector3(p1.x, p1.y, -hz));

                uvs.Add(new Vector2(u0, 0f));
                uvs.Add(new Vector2(u0, 1f));
                uvs.Add(new Vector2(u1, 1f));
                uvs.Add(new Vector2(u1, 0f));

                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }

            var mesh = new Mesh { name = "ExtrudedProfile" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Revolves a 2D (radius, axialX) profile around the +X weapon barrel axis.
        /// </summary>
        public static Mesh CreateLatheAlongX(Vector2[] radiusAxialPoints, int segments = 24, bool closeEnds = true)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int rings = radiusAxialPoints.Length;
            for (int r = 0; r < rings; r++)
            {
                float rad = Mathf.Max(0f, radiusAxialPoints[r].x);
                float x = radiusAxialPoints[r].y;
                float v = rings > 1 ? (float)r / (rings - 1) : 0f;

                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float ang = u * Mathf.PI * 2f;
                    float y = Mathf.Cos(ang) * rad;
                    float z = Mathf.Sin(ang) * rad;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segments + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * stride + s;
                    int b = (r + 1) * stride + s;
                    int c = (r + 1) * stride + s + 1;
                    int d = r * stride + s + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            if (closeEnds && rings >= 2)
            {
                if (radiusAxialPoints[0].x > 0.0001f)
                {
                    int cIdx = verts.Count;
                    float x0 = radiusAxialPoints[0].y;
                    verts.Add(new Vector3(x0, 0f, 0f));
                    uvs.Add(new Vector2(0.5f, 0.5f));
                    for (int s = 0; s < segments; s++)
                    {
                        tris.Add(cIdx);
                        tris.Add(s);
                        tris.Add(s + 1);
                    }
                }
                if (radiusAxialPoints[rings - 1].x > 0.0001f)
                {
                    int cIdx = verts.Count;
                    int baseIdx = (rings - 1) * stride;
                    float x1 = radiusAxialPoints[rings - 1].y;
                    verts.Add(new Vector3(x1, 0f, 0f));
                    uvs.Add(new Vector2(0.5f, 0.5f));
                    for (int s = 0; s < segments; s++)
                    {
                        tris.Add(cIdx);
                        tris.Add(baseIdx + s + 1);
                        tris.Add(baseIdx + s);
                    }
                }
            }

            var mesh = new Mesh { name = "LatheAlongX" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// True MIL-STD-1913 Picatinny rail along +X with trapezoidal dovetail base and transverse recoil slots.
        /// </summary>
        public static Mesh CreatePicatinnyRail(int slotCount, float slotPitch = 0.010f, float width = 0.0212f, float totalHeight = 0.0095f)
        {
            var combine = new List<CombineInstance>();
            float totalLen = slotCount * slotPitch;
            float baseH = totalHeight * 0.52f;
            float lugH = totalHeight * 0.48f;
            float lugLen = slotPitch * 0.52f;

            // Continuous dovetail spine
            Mesh spine = CreateBeveledBox(totalLen, baseH, width * 0.78f, 0.001f);
            combine.Add(new CombineInstance
            {
                mesh = spine,
                transform = Matrix4x4.TRS(new Vector3(0f, baseH * 0.5f, 0f), Quaternion.identity, Vector3.one)
            });

            // Transverse Picatinny lugs
            Mesh lug = CreateBeveledBox(lugLen, lugH, width, 0.0012f);
            float startX = -totalLen * 0.5f + slotPitch * 0.5f;
            for (int i = 0; i < slotCount; i++)
            {
                combine.Add(new CombineInstance
                {
                    mesh = lug,
                    transform = Matrix4x4.TRS(
                        new Vector3(startX + i * slotPitch, baseH + lugH * 0.5f, 0f),
                        Quaternion.identity,
                        Vector3.one)
                });
            }

            var mesh = new Mesh { name = "PicatinnyRail" };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// HK416 free-float 4-rail handguard with core octagonal shroud, cooling ribs, and 4 Picatinny rails.
        /// </summary>
        public static Mesh CreateQuadRailHandguard(float length = 0.235f)
        {
            var combine = new List<CombineInstance>();

            // Central octagonal shroud shell
            Mesh core = CreateBeveledBox(length, 0.044f, 0.042f, 0.010f);
            combine.Add(new CombineInstance { mesh = core, transform = Matrix4x4.identity });

            // Front collar lug & rear barrel-nut interface flange
            Mesh rearCollar = CreateBeveledBox(0.028f, 0.052f, 0.048f, 0.006f);
            combine.Add(new CombineInstance
            {
                mesh = rearCollar,
                transform = Matrix4x4.TRS(new Vector3(-length * 0.5f + 0.014f, -0.004f, 0f), Quaternion.identity, Vector3.one)
            });

            int slots = Mathf.Max(8, Mathf.FloorToInt((length - 0.012f) / 0.0105f));
            Mesh rail = CreatePicatinnyRail(slots, 0.0105f, 0.021f, 0.0085f);

            // Top rail (+Y)
            combine.Add(new CombineInstance
            {
                mesh = rail,
                transform = Matrix4x4.TRS(new Vector3(0f, 0.021f, 0f), Quaternion.identity, Vector3.one)
            });
            // Bottom rail (-Y)
            combine.Add(new CombineInstance
            {
                mesh = rail,
                transform = Matrix4x4.TRS(new Vector3(0f, -0.021f, 0f), Quaternion.Euler(180f, 0f, 0f), Vector3.one)
            });
            // Left rail (+Z)
            combine.Add(new CombineInstance
            {
                mesh = rail,
                transform = Matrix4x4.TRS(new Vector3(0f, 0f, 0.020f), Quaternion.Euler(90f, 0f, 0f), Vector3.one)
            });
            // Right rail (-Z)
            combine.Add(new CombineInstance
            {
                mesh = rail,
                transform = Matrix4x4.TRS(new Vector3(0f, 0f, -0.020f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one)
            });

            var mesh = new Mesh { name = "HK416QuadRail" };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Curved 30-round 5.56 STANAG / HK Maritime steel magazine with vertical stiffening ribs.
        /// </summary>
        public static Mesh CreateCurvedMagazine(float widthX = 0.062f, float thicknessZ = 0.023f, float arcRadius = 0.42f, float totalHeight = 0.195f)
        {
            const int segs = 12;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = widthX * 0.5f;
            float ht = thicknessZ * 0.5f;

            // Cross-section with HK steel rib indentations along Z sides
            Vector2[] sec =
            {
                new Vector2(-hw, -ht * 0.85f),
                new Vector2(-hw * 0.35f, -ht),
                new Vector2( hw * 0.35f, -ht),
                new Vector2( hw, -ht * 0.85f),
                new Vector2( hw,  ht * 0.85f),
                new Vector2( hw * 0.35f,  ht),
                new Vector2(-hw * 0.35f,  ht),
                new Vector2(-hw,  ht * 0.85f)
            };

            int sn = sec.Length;
            float maxAngle = totalHeight / arcRadius;
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float a = t * maxAngle;
                // Curve gently forward (+X) as it descends (-Y)
                float cx = arcRadius * (1f - Mathf.Cos(a));
                float cy = -arcRadius * Mathf.Sin(a);
                Vector2 tangentX = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

                for (int j = 0; j < sn; j++)
                {
                    float px = cx + tangentX.x * sec[j].x;
                    float py = cy + tangentX.y * sec[j].x;
                    float pz = sec[j].y;
                    verts.Add(new Vector3(px, py, pz));
                    uvs.Add(new Vector2((float)j / sn, t));
                }
            }

            for (int i = 0; i < segs; i++)
            {
                for (int j = 0; j < sn; j++)
                {
                    int jn = (j + 1) % sn;
                    int a = i * sn + j;
                    int b = (i + 1) * sn + j;
                    int c = (i + 1) * sn + jn;
                    int d = i * sn + jn;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            // Bottom floorplate cap
            int botStart = segs * sn;
            int centerIdx = verts.Count;
            Vector3 avg = Vector3.zero;
            for (int j = 0; j < sn; j++) avg += verts[botStart + j];
            verts.Add(avg / sn);
            uvs.Add(new Vector2(0.5f, 1f));
            for (int j = 0; j < sn; j++)
            {
                int jn = (j + 1) % sn;
                tris.Add(centerIdx);
                tris.Add(botStart + jn);
                tris.Add(botStart + j);
            }

            var mesh = new Mesh { name = "CurvedMagazine30" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Bottlenecked 5.56x45mm NATO cartridge (brass case + spitzer copper jacketed bullet).
        /// </summary>
        public static Mesh CreateCartridge556()
        {
            Vector2[] profile =
            {
                new Vector2(0.0047f, -0.0285f), // rim
                new Vector2(0.0047f, -0.0272f),
                new Vector2(0.0039f, -0.0265f), // extractor groove
                new Vector2(0.0047f, -0.0252f), // case head
                new Vector2(0.0045f, -0.0025f), // tapered body
                new Vector2(0.0031f,  0.0025f), // shoulder
                new Vector2(0.0031f,  0.0095f), // neck
                new Vector2(0.00285f, 0.0096f), // bullet base
                new Vector2(0.0026f,  0.0175f), // ogive
                new Vector2(0.0014f,  0.0240f),
                new Vector2(0.0002f,  0.0285f)  // spitzer tip
            };
            return CreateLatheAlongX(profile, 14, true);
        }

        /// <summary>
        /// Authentic 7-lug rotating HK416 bolt head with extractor claw geometry.
        /// </summary>
        public static Mesh CreateBoltHead7Lug()
        {
            var combine = new List<CombineInstance>();
            Vector2[] shaftProfile =
            {
                new Vector2(0.0056f, -0.044f),
                new Vector2(0.0056f,  0.000f),
                new Vector2(0.0074f,  0.002f),
                new Vector2(0.0074f,  0.014f)
            };
            Mesh shaft = CreateLatheAlongX(shaftProfile, 16, true);
            combine.Add(new CombineInstance { mesh = shaft, transform = Matrix4x4.identity });

            Mesh lug = CreateBeveledBox(0.0072f, 0.0034f, 0.0034f, 0.0006f);
            for (int i = 0; i < 7; i++)
            {
                float ang = i * (360f / 7f);
                Quaternion rot = Quaternion.Euler(ang, 0f, 0f);
                Vector3 pos = rot * new Vector3(0.0102f, 0.0078f, 0f);
                combine.Add(new CombineInstance
                {
                    mesh = lug,
                    transform = Matrix4x4.TRS(pos, rot, Vector3.one)
                });
            }

            var mesh = new Mesh { name = "BoltHead7Lug" };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 3D helical spring along +X for buffer recoil spring and piston return spring.
        /// </summary>
        public static Mesh CreateHelicalSpring(float coilRadius, float wireRadius, float length, int coils)
        {
            int stepsPerCoil = 12;
            int totalSteps = Mathf.Max(12, coils * stepsPerCoil);
            int ringSides = 6;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= totalSteps; i++)
            {
                float t = (float)i / totalSteps;
                float theta = t * coils * Mathf.PI * 2f;
                float x = (t - 0.5f) * length;
                Vector3 center = new Vector3(x, Mathf.Cos(theta) * coilRadius, Mathf.Sin(theta) * coilRadius);
                Vector3 radial = new Vector3(0f, Mathf.Cos(theta), Mathf.Sin(theta));
                Vector3 tangent = new Vector3(length / (coils * Mathf.PI * 2f), -Mathf.Sin(theta) * coilRadius, Mathf.Cos(theta) * coilRadius).normalized;
                Vector3 binormal = Vector3.Cross(tangent, radial).normalized;

                for (int s = 0; s <= ringSides; s++)
                {
                    float phi = (float)s / ringSides * Mathf.PI * 2f;
                    Vector3 p = center + (radial * Mathf.Cos(phi) + binormal * Mathf.Sin(phi)) * wireRadius;
                    verts.Add(p);
                    uvs.Add(new Vector2((float)s / ringSides, t * coils));
                }
            }

            int stride = ringSides + 1;
            for (int i = 0; i < totalSteps; i++)
            {
                for (int s = 0; s < ringSides; s++)
                {
                    int a = i * stride + s;
                    int b = (i + 1) * stride + s;
                    int c = (i + 1) * stride + s + 1;
                    int d = i * stride + s + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "HelicalSpring" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}