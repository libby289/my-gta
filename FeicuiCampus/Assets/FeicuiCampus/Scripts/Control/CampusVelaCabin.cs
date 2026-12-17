using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // Vehicle coordinates are metres from the Blender chassis origin.
    internal sealed class CampusVelaCabin
    {
        internal static readonly Vector3 Hub = new(-.424f, .865f, -.019f);
        private static readonly Quaternion ColumnTilt = Quaternion.Euler(15f, 0f, 0f);
        private static readonly int[] Digits = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
        private readonly CampusModel model = new();
        private readonly Transform pivot;
        private readonly Mesh display;
        private readonly List<int> segments = new(28 * 6);
        private int lastSpeed = -1, lastGear;

        internal CampusVelaCabin(Transform parent)
        {
            Transform rim = null;
            foreach (var mesh in parent.GetComponentsInChildren<MeshFilter>(true))
                if (mesh.name == "VelaHandwheel") { rim = mesh.transform; break; }
            if (!rim) throw new System.InvalidOperationException("Re-export VELA_GT.fbx with left_drive.py to bind the steering rim.");
            pivot = CampusModel.Pivot(parent, "Steering · spindle", Hub);
            pivot.localRotation = ColumnTilt;
            rim.SetParent(pivot, true);
            var mount = CampusModel.Pivot(parent, "Steering · column", Hub);
            mount.localRotation = ColumnTilt;
            var cover = model.Parts(mount);
            var satin = model.Surface("Steering · satin casing", CampusModel.Tone(0x202427), .34f, .28f);
            cover.Cylinder(satin, new(0, 0, .169f), .077f, .30f, new(90, 0, 0));
            cover.Cylinder(satin, new(0, 0, .063f), .107f, .038f, new(90, 0, 0));
            cover.Bake();
            display = MakeDisplay(parent);
            Pose(0, 0, false);
        }

        internal static Quaternion WheelRotation(float input) => ColumnTilt * Quaternion.AngleAxis(-input * 57f, Vector3.forward);
        internal static Vector3 Grip(int side, float input) => Hub + WheelRotation(input) * new Vector3(side * .14f, .022f, 0);

        internal void Pose(float input, float speed, bool engaged)
        {
            pivot.localRotation = WheelRotation(input);
            int value = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(speed)), 0, 200);
            int gear = !engaged ? 115 : speed < -.8f ? 80 : 94; // seven-segment P, r, d
            if (lastSpeed == value && lastGear == gear) return;
            lastSpeed = value;
            lastGear = gear;
            segments.Clear();
            Character(0, gear);
            if (value >= 100) Character(1, Digits[value / 100]);
            if (value >= 10) Character(2, Digits[value / 10 % 10]);
            Character(3, Digits[value % 10]);
            display.SetTriangles(segments, 0, false);
        }

        private void Character(int digit, int mask)
        {
            for (int seg = 0; seg < 7; seg++)
            {
                if ((mask & 1 << seg) == 0) continue;
                int start = (digit * 7 + seg) * 4;
                segments.Add(start); segments.Add(start + 1); segments.Add(start + 2);
                segments.Add(start); segments.Add(start + 2); segments.Add(start + 3);
            }
        }

        private Mesh MakeDisplay(Transform parent)
        {
            var panel = CampusModel.Pivot(parent, "Cluster · speed and gear", new(0, .8955f, .2004f));
            var filter = panel.gameObject.AddComponent<MeshFilter>();
            var r = panel.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = model.Surface("Cluster · mint phosphor", CampusModel.Tone(0xB7FCF3), .27f, 0f, 1.9f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var vertices = new List<Vector3>(112);
            var normals = new List<Vector3>(112);
            foreach (float x in new[] { -.514f, -.369f, -.353f, -.337f })
            {
                Bar(x, .0105f, .0114f, .0017f);
                Bar(x+.0056f, .00525f, .0017f, .009f);
                Bar(x+.0056f, -.00525f, .0017f, .009f);
                Bar(x, -.0105f, .0114f, .0017f);
                Bar(x-.0056f, -.00525f, .0017f, .009f);
                Bar(x-.0056f, .00525f, .0017f, .009f);
                Bar(x, 0, .0114f, .0017f);
            }
            var mesh = new Mesh { name = "Digital readout" };
            mesh.MarkDynamic();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            return mesh;

            void Bar(float x, float y, float width, float height)
            {
                float w = width * .5f, h = height * .5f;
                vertices.Add(new Vector3(x-w, y-h, 0));
                vertices.Add(new Vector3(x-w, y+h, 0));
                vertices.Add(new Vector3(x+w, y+h, 0));
                vertices.Add(new Vector3(x+w, y-h, 0));
                for (int i = 0; i < 4; ++i) normals.Add(Vector3.back);
            }
        }

        internal void Release()
        {
            if (display) Object.Destroy(display);
            model.Release();
        }
    }
}
