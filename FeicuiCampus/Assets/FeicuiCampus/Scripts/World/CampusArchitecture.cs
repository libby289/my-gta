using UnityEngine;

namespace FeicuiCampus
{
    public static class CampusArchitecture
    {
        internal const float DoorHalfWidth = 1.20f;
        internal const float DoorClearHeight = 2.30f;
        internal const float FacadeThresholdOffset = -.25f;
        internal const float FacadeThresholdFloor = .56f;
        internal const float VestibuleLiningThickness = .10f;

        private static Font _worldFont;
        private static Material _worldFontMaterial;

        public static void Sign(Transform parent, string name, string text, Vector3 position, float size, Color color,
            float yaw = 0, bool chinese = false, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            if (!_worldFont)
            {
                string[] families = { "Microsoft YaHei", "Microsoft JhengHei", "Noto Sans CJK SC", "DengXian", "Arial" };
                _worldFont = Font.CreateDynamicFontFromOSFont(families, 64);
            }
            if (!_worldFont) return;
            if (!_worldFontMaterial)
            {
                var shader = Resources.Load<Shader>("WorldText");
                if (shader)
                {
                    _worldFontMaterial = new Material(shader) { name = "Campus signs · depth-tested text" };
                    _worldFontMaterial.mainTexture = _worldFont.material.mainTexture;
                    Font.textureRebuilt -= MatchFontAtlas;
                    Font.textureRebuilt += MatchFontAtlas;
                }
            }
            var go = CampusGeometry.Child(parent, name);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var label = go.AddComponent<TextMesh>();
            label.font = _worldFont;
            label.text = text;
            label.fontSize = 64;
            label.characterSize = size * .100f;
            label.anchor = alignment;
            label.alignment = alignment == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center;
            label.fontStyle = chinese ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _worldFontMaterial ? _worldFontMaterial : _worldFont.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void MatchFontAtlas(Font font)
        {
            if (font == _worldFont && _worldFontMaterial) _worldFontMaterial.mainTexture = font.material.mainTexture;
        }

        public static void Facade(Transform parent, CampusBuilding data, CampusMaterials m)
        {
            if (data.Id == "library")
            {
                CampusLandmarkExteriors.BuildLibrary(parent, data, m);
                return;
            }
            var root = CampusGeometry.Child(parent, data.Name).transform;
            root.SetPositionAndRotation(data.Position, data.Rotation);
            if (CampusAuthoredExteriors.TryAttach(root, data))
            {
                BuildAuthoredEntrance(root, data, m);
                return;
            }
            var batch = new CampusMeshBatch(root);
            float floorWidth = data.Width, floorDepth = data.Depth, height = data.Height;
            float frontZ = -floorDepth * .5f;
            float threshold = frontZ + FacadeThresholdOffset;
            float head = FacadeThresholdFloor + DoorClearHeight;
            float vestibuleBack = frontZ + 3.00f;
            float masonryBack = vestibuleBack + VestibuleLiningThickness;
            float openingHalf = DoorHalfWidth + VestibuleLiningThickness;
            float openingTop = head + VestibuleLiningThickness;
            bool stoneBase = data.Kind == CampusBuildingKind.Library || data.Kind == CampusBuildingKind.Reception;
            var body = stoneBase ? m.Limestone : Wall(data.Kind, m);
            float firstFloor = stoneBase ? 3.8f : 3.45f;
            batch.Box(m.Curbs, new Vector3(0, .13f, 0), new Vector3(floorWidth + .9f, .26f, floorDepth + .86f));
            BuildEntryWall(root, batch, body, "Building collision", floorWidth * .5f,
                0, height, frontZ, masonryBack, openingHalf, openingTop);
            EntryBox(root, batch, body, "Building collision · rear",
                new Vector3(-floorWidth * .5f, 0, masonryBack), new Vector3(floorWidth * .5f, height, -frontZ));
            batch.Box(m.Limestone, new Vector3(0, firstFloor, 0), new Vector3(floorWidth + .38f, .20f, floorDepth + .38f));
            batch.Box(m.DarkTrim, new Vector3(0, height - .22f, 0), new Vector3(floorWidth + .70f, .33f, floorDepth + .70f));
            batch.Box(data.Kind == CampusBuildingKind.Sport ? m.Jade : m.Limestone, new Vector3(0, height + .07f, 0),
                new Vector3(floorWidth + .49f, .28f, floorDepth + .49f));
            batch.Box(m.Curbs, new Vector3(0, height + .33f, 0), new Vector3(floorWidth * .43f, .42f, floorDepth * .36f));
            batch.Box(m.DarkTrim, new Vector3(floorWidth * .25f, height + .43f, floorDepth * .20f), new Vector3(3.1f, .8f, 1.6f));
            for (int i = 0; i < 3; ++i)
                batch.Box(m.Metal, new Vector3(floorWidth * .25f + (i - 1) * .84f, height + .85f, floorDepth * .20f), new Vector3(.58f, .09f, .90f));

            for (int face = 0; face < 4; ++face)
                Windows(batch, data, m, face, firstFloor);

            float entryWidth = data.Kind == CampusBuildingKind.Library ? 11.5f : Mathf.Min(7.8f, floorWidth * .36f);
            float vestibule = data.Kind == CampusBuildingKind.Library ? 4.0f : 3.05f;
            BuildFacadeApproach(root, batch, m, frontZ, vestibuleBack, entryWidth + 5.6f, data.Id == "dorm-m" ? 3.8f : 7.3f);
            for (int i = -2; i <= 2; ++i)
                batch.Box(m.Curbs, new Vector3(i * (entryWidth + 5.4f) / 5f, .126f, frontZ - 3.45f), new Vector3(.025f, .012f, 7.55f));

            float glazingZ = threshold + .09f;
            BuildEntryWall(root, batch, m.Ink, "Vestibule surround", entryWidth * .5f,
                .08f, vestibule + .08f, glazingZ + .031f, frontZ + .019f, openingHalf, openingTop);
            for (int side = -1; side <= 1; side += 2)
            {
                Sidelight(m.Glass, vestibule * .49f + .10f, glazingZ, (entryWidth - .27f) * .5f, vestibule - .27f, .06f);
                Sidelight(m.Metal, 2.23f, glazingZ - .047f, entryWidth * .5f, .085f, .09f);
                Sidelight(m.BrightGlass, 1.15f, glazingZ - .055f, (entryWidth - .1f) * .5f, .09f, .035f);
                batch.Box(m.Limestone, new Vector3(side * (entryWidth * .5f + .45f), vestibule * .5f, frontZ - 2.10f),
                    new Vector3(.50f, vestibule, .50f));

                void Sidelight(Material material, float y, float z, float outer, float h, float d) =>
                    batch.Box(material, new Vector3(side * (outer + openingHalf) * .5f, y, z),
                        new Vector3(outer - openingHalf, h, d));
            }
            for (int i = -3; i <= 3; ++i)
            {
                float x = i * (entryWidth - .1f) / 6f;
                if (Mathf.Abs(x) - .0475f >= openingHalf)
                    batch.Box(m.Metal, new Vector3(x, vestibule * .5f + .06f, glazingZ - .04f), new Vector3(.095f, vestibule, .085f));
            }
            BuildOpenGlassDoors(root, batch, m, m.Metal, threshold, FacadeThresholdFloor);
            BuildVestibule(root, batch, m, FacadeThresholdFloor, threshold, vestibuleBack);
            batch.Box(m.DarkTrim, new Vector3(0, vestibule + .13f, frontZ - 1.39f), new Vector3(entryWidth + 2.3f, .31f, 3.28f));
            batch.Box(m.Lamp, new Vector3(0, vestibule - .033f, frontZ - 2.62f), new Vector3(entryWidth, .043f, .085f));
            batch.Box(m.RoadReflector, new Vector3(0, .143f, frontZ - .75f), new Vector3(entryWidth * .67f, .018f, .12f));
            batch.Box(m.Ink, new Vector3(0, vestibule + .77f, frontZ - 1.51f), new Vector3(entryWidth + 2.3f, 1.03f, .28f));
            Sign(root, "Chinese building sign", data.Name, new Vector3(0, vestibule + .90f, frontZ - 1.66f),
                data.Kind == CampusBuildingKind.Library ? 1.05f : .86f, CampusMaterials.Paint("F5DDAC"), chinese: true);
            Sign(root, "English building sign", data.Eng, new Vector3(0, vestibule + .53f, frontZ - 1.67f), .43f, CampusMaterials.Paint("B0CAC4"));

            if (data.Kind == CampusBuildingKind.Library)
            {
                batch.Box(m.Limestone, new Vector3(-floorWidth * .28f, height * .51f, frontZ - 1.35f), new Vector3(3.35f, height + 1.3f, 3.0f));
                batch.Box(m.Limestone, new Vector3(floorWidth * .28f, height * .51f, frontZ - 1.35f), new Vector3(3.35f, height + 1.3f, 3.0f));
                batch.Box(m.DarkTrim, new Vector3(0, height * .76f, frontZ - .68f), new Vector3(floorWidth * .46f, height * .32f, 1.38f));
                for (int i = -4; i <= 4; ++i)
                {
                    batch.Box(i % 3 == 0 ? m.BrightGlass : m.Glass, new Vector3(i * 2.1f, height * .76f, frontZ - 1.40f),
                        new Vector3(1.97f, height * .29f, .10f));
                    batch.Box(m.Metal, new Vector3(i * 2.1f, height * .76f, frontZ - 1.46f), new Vector3(.082f, height * .29f, .05f));
                }
            }
            else if (data.Kind == CampusBuildingKind.Science)
            {
                batch.Box(m.DarkTrim, new Vector3(floorWidth * .30f, height * .55f, frontZ - .52f),
                    new Vector3(floorWidth * .19f, height * .88f, .95f));
                for (int i = 0; i < 9; ++i)
                    batch.Box(i % 2 == 0 ? m.BrightGlass : m.Glass, new Vector3(floorWidth * .30f, height * (.15f + .087f * i), frontZ - 1.01f),
                        new Vector3(floorWidth * .181f, height * .080f, .10f));
                batch.Box(m.Metal, new Vector3(0, height + .84f, -.12f * floorDepth), new Vector3(floorWidth * .38f, 1.67f, floorDepth * .37f));
            }

            CampusGeometry.Collider(root, "Vestibule canopy collision", new Vector3(0, vestibule + .13f, frontZ - 1.39f), new Vector3(entryWidth + 2.3f, .29f, 3.2f));
            for (int side = -1; side <= 1; side += 2)
                CampusGeometry.Collider(root, "Vestibule column collision", new Vector3(side * (entryWidth * .5f + .45f), vestibule * .5f, frontZ - 2.10f),
                    new Vector3(.50f, vestibule, .50f));
            CampusDressing.Facade(batch, data, m);
            batch.Flush(data.Eng + " · masonry and glazing");
        }

        private static void BuildAuthoredEntrance(Transform root, CampusBuilding data, CampusMaterials m)
        {
            var batch = new CampusMeshBatch(root);
            float halfWidth = data.Width * .5f;
            float front = -data.Depth * .5f;
            float vestibuleBack = front + 3f;
            float masonryBack = vestibuleBack + VestibuleLiningThickness;
            float openingHalf = DoorHalfWidth + VestibuleLiningThickness;
            float openingTop = data.DoorFloor + DoorClearHeight + VestibuleLiningThickness;
            if (data.Id != "innovation")
                BuildEntryWall(root, null, null, "Building collision", halfWidth,
                    0, data.Id == "science" ? 16.62f : data.Height, front, masonryBack, openingHalf, openingTop);
            if (data.Id == "science")
            {
                // Preserve the recessed rear court between the two towers and the overhead link.
                foreach (int side in new[] { -1, 1 })
                {
                    CampusGeometry.Collider(root, "Science wing", new Vector3(side * 54.25f, 8.08f, 0),
                        new Vector3(83.5f, 16.16f, 54.7f));
                    float upper = data.Height - 16.16f;
                    CampusGeometry.Collider(root, "Science tower", new Vector3(side * 34.45f, 16.16f + upper / 2, 11.735f),
                        new Vector3(42.4f, upper, 30.97f));
                }
                CampusGeometry.Collider(root, "Glazed hall", new Vector3(0, 5, -20.5f), new Vector3(25, 10, 7.9f));
                CampusGeometry.Collider(root, "North skywalk", new Vector3(0, 11.5f, 20), new Vector3(26.6f, 7, 13.1f));
            }
            else if (data.Id == "innovation")
            {
                CampusWorkshop.BuildColliders(root, data);
            }
            else
            {
                EntryBox(root, null, null, "Building collision · rear",
                    new Vector3(-halfWidth, 0, masonryBack), new Vector3(halfWidth, data.Height, -front));
            }

            if (data.Kind == CampusBuildingKind.Residence)
            {
                CampusGeometry.Collider(root, "Residence north wing", new Vector3(0, data.Height * .5f, data.CourtSpan),
                    new Vector3(data.Width, data.Height, data.Depth));
                CampusGeometry.Collider(root, "Residence stair link", new Vector3(data.CourtLinkX, data.Height * .5f, data.CourtSpan * .5f),
                    new Vector3(data.CourtLinkWidth, data.Height, data.CourtGap));
                if (data.HasEastCourtWing)
                {
                    float mid = data.CourtSpan * .5f;
                    const float gap = 3.2f, soffit = 3.45f;
                    CourtSide(data.CourtInnerX, data.CourtOuterX, data.CourtGap * .5f);
                    CourtSide(data.CourtCoreX, data.CourtInnerX, 7.6f);
                    void CourtSide(float west, float east, float half)
                    {
                        float x = (west + east) * .5f;
                        CampusGeometry.Collider(root, "Residence covered passage",
                            new Vector3(x, (soffit + data.Height) * .5f, mid),
                            new Vector3(east - west, data.Height - soffit, gap * 2f));
                        for (int sign = -1; sign <= 1; sign += 2)
                            CampusGeometry.Collider(root, "Residence east stair",
                                new Vector3(x, data.Height * .5f, mid + sign * (half + gap) * .5f),
                                new Vector3(east - west, data.Height, half - gap));
                    }
                }
            }

            float entryWidth = Mathf.Min(7.8f, data.Width * .36f);
            float canopyHeight = data.Kind == CampusBuildingKind.Library ? 4f : 3.05f;
            BuildFacadeApproach(root, batch, m, front, vestibuleBack, entryWidth + 5.6f, data.Id == "dorm-m" ? 3.8f : 7.3f);
            BuildOpenGlassDoors(root, batch, m, m.Metal, data.DoorLocalZ, data.DoorFloor);
            BuildVestibule(root, batch, m, data.DoorFloor, data.DoorLocalZ, vestibuleBack);
            CampusGeometry.Collider(root, "Vestibule canopy collision",
                new Vector3(0, canopyHeight + .13f, front - 1.39f), new Vector3(entryWidth + 2.3f, .29f, 3.2f));
            for (int side = -1; side <= 1; side += 2)
                CampusGeometry.Collider(root, "Vestibule column collision",
                    new Vector3(side * (entryWidth * .5f + .45f), canopyHeight * .5f, front - 2.10f),
                    new Vector3(.50f, canopyHeight, .50f));
            batch.Flush("Approach, sliding doors and vestibule");
        }

        private static void BuildFacadeApproach(Transform root, CampusMeshBatch batch, CampusMaterials m,
            float front, float vestibuleBack, float apronWidth, float apronDepth)
        {
            const float pavingTop = .125f, halfRampWidth = 1.60f;
            // The new west residence has only 3.8 m between its wall and the service lane.
            float rampStart = front - apronDepth + .05f, landingStart = front - Mathf.Min(2f, apronDepth * .40f);
            EntryBox(root, batch, m.Paving, "Entry paving", new Vector3(-apronWidth * .5f, 0, front - apronDepth),
                new Vector3(apronWidth * .5f, pavingTop, front + .40f));
            // Lift the center landing over the existing curb and continuous limestone plinth.
            EntryBox(root, batch, m.Paving, "Entry landing and floor", new Vector3(-halfRampWidth, 0, landingStart),
                new Vector3(halfRampWidth, FacadeThresholdFloor, vestibuleBack));

            var low = new Vector3(0, pavingTop, rampStart);
            var high = new Vector3(0, FacadeThresholdFloor, landingStart);
            var across = Vector3.right * halfRampWidth;
            batch.Quad(m.Paving, low - across, high - across, high + across, low + across);
            var foot = new Vector3(0, pavingTop, landingStart);
            batch.Triangle(m.Paving, low - across, foot - across, high - across);
            batch.Triangle(m.Paving, low + across, high + across, foot + across);

            // The rotated box's upper face runs exactly between the two flat surfaces.
            const float thickness = .16f;
            var slope = high - low;
            var pitch = Quaternion.FromToRotation(Vector3.forward, slope);
            var center = (low + high) * .5f - (pitch * Vector3.up) * (thickness * .5f);
            var ramp = CampusGeometry.Collider(root, "Entry ramp", center, new Vector3(halfRampWidth * 2f, thickness, slope.magnitude));
            ramp.transform.localRotation = pitch;
        }

        // The backing is solid beside and above the opening. A null root builds visual backing only.
        internal static void BuildEntryWall(Transform root, CampusMeshBatch batch, Material material, string name,
            float halfWidth, float bottom, float top, float front, float back, float openingHalf, float openingTop)
        {
            EntryBox(root, batch, material, name + " · left",
                new Vector3(-halfWidth, bottom, front), new Vector3(-openingHalf, top, back));
            EntryBox(root, batch, material, name + " · right",
                new Vector3(openingHalf, bottom, front), new Vector3(halfWidth, top, back));
            EntryBox(root, batch, material, name + " · lintel",
                new Vector3(-openingHalf, openingTop, front), new Vector3(openingHalf, top, back));
        }

        internal static void EntryBox(Transform root, CampusMeshBatch batch, Material material, string name, Vector3 min, Vector3 max)
        {
            var center = (min + max) * .5f;
            var size = max - min;
            batch?.Box(material, center, size);
            if (root) CampusGeometry.Collider(root, name, center, size);
        }

        internal static void BuildOpenGlassDoors(Transform root, CampusMeshBatch batch, CampusMaterials m,
            Material frame, float threshold, float floor)
        {
            const float jamb = VestibuleLiningThickness, leafWidth = 1.18f, stile = .054f;
            float head = floor + DoorClearHeight;
            float leafHalf = DoorHalfWidth + jamb + leafWidth;
            EntryBox(root, batch, frame, "Open entry door track", new Vector3(-leafHalf, head, threshold - .14f),
                new Vector3(leafHalf, head + .09f, threshold + .14f));
            // The visual sill sits over the continuous floor collider.
            batch.Box(frame, new Vector3(0, floor + .007f, threshold), new Vector3(DoorHalfWidth * 2f, .01f, .13f));
            for (int side = -1; side <= 1; side += 2)
            {
                var jambCenter = new Vector3(side * (DoorHalfWidth + jamb * .5f), (floor + head) * .5f, threshold);
                var jambSize = new Vector3(jamb, DoorClearHeight, .20f);
                batch.Box(frame, jambCenter, jambSize);
                CampusGeometry.Collider(root, "Open entry door jamb", jambCenter, jambSize);

                // Park each leaf over its sidelight, leaving the entire width between jambs clear.
                float x = side * (leafHalf - leafWidth * .5f), z = threshold - .065f;
                float bottom = floor + .028f, top = head - .025f;
                float y = (bottom + top) * .5f, height = top - bottom;
                batch.Box(m.Glass, new Vector3(x, y, z), new Vector3(leafWidth - stile, height - stile, .034f));
                for (int edge = -1; edge <= 1; edge += 2)
                {
                    batch.Box(frame, new Vector3(x + edge * (leafWidth - stile) * .5f, y, z), new Vector3(stile, height, .074f));
                    batch.Box(frame, new Vector3(x, y + edge * (height - stile) * .5f, z), new Vector3(leafWidth - 2f * stile, stile, .074f));
                }
                batch.Box(m.BrightGlass, new Vector3(x, floor + 1.11f, z - .020f), new Vector3(leafWidth - 2f * stile, .055f, .010f));
                batch.Box(frame, new Vector3(x - side * (leafWidth * .5f - .15f), floor + 1.05f, z - .052f),
                    new Vector3(.045f, .31f, .077f));
                CampusGeometry.Collider(root, "Parked glass entry door", new Vector3(x, y, z), new Vector3(leafWidth, height, .074f));
            }
        }

        internal static void BuildVestibule(Transform root, CampusMeshBatch batch, CampusMaterials m,
            float floor, float threshold, float back)
        {
            const float lining = VestibuleLiningThickness;
            float start = threshold + .10f, head = floor + DoorClearHeight;
            EntryBox(root, batch, m.Limestone, "Vestibule left wall",
                new Vector3(-DoorHalfWidth - lining, floor, start), new Vector3(-DoorHalfWidth, head, back));
            EntryBox(root, batch, m.Limestone, "Vestibule right wall",
                new Vector3(DoorHalfWidth, floor, start), new Vector3(DoorHalfWidth + lining, head, back));
            EntryBox(root, batch, m.Plaster, "Vestibule ceiling", new Vector3(-DoorHalfWidth - lining, head, start),
                new Vector3(DoorHalfWidth + lining, head + lining, back));
            EntryBox(root, batch, m.Limestone, "Vestibule back wall", new Vector3(-DoorHalfWidth - lining, floor, back),
                new Vector3(DoorHalfWidth + lining, head + lining, back + lining));
            batch.Box(m.Floorwood, new Vector3(0, floor + .45f, back - .014f), new Vector3(DoorHalfWidth * 2f, .89f, .027f));
            batch.Box(m.Lamp, new Vector3(0, head - .29f, back - .022f), new Vector3(1.95f, .048f, .042f));
        }

        private static Material Wall(CampusBuildingKind kind, CampusMaterials m)
        {
            switch (kind)
            {
                case CampusBuildingKind.Science: return m.Plaster;
                case CampusBuildingKind.Library: return m.Limestone;
                case CampusBuildingKind.Sport: return m.Curbs;
                case CampusBuildingKind.Arts: return m.Orange;
                case CampusBuildingKind.Dining: return m.Plaster;
                default: return m.Brick;
            }
        }

        private static void Windows(CampusMeshBatch batch, CampusBuilding data, CampusMaterials m, int face, float firstFloor)
        {
            bool depthFace = face == 0 || face == 2;
            float width = depthFace ? data.Width : data.Depth;
            float depth = depthFace ? data.Depth : data.Width;
            float yaw = face * 90;
            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
            int floors = Mathf.RoundToInt((data.Height - .8f) / 3.25f);
            int bays = Mathf.Max(2, Mathf.RoundToInt(width / 4.25f));
            float spacing = (width - 1.5f) / bays;
            float z = -depth * .5f;
            for (int level = 0; level < floors; ++level)
            {
                float y = Mathf.Lerp(2.22f, data.Height - 1.62f, level / Mathf.Max(1f, floors - 1));
                if (level > 0 && (data.Kind == CampusBuildingKind.Residence || data.Kind == CampusBuildingKind.Sport))
                    batch.Box(m.Limestone, rotation * new Vector3(0, y - 1.25f, z - .12f), new Vector3(width, .11f, .25f), yaw);
                for (int col = 0; col < bays; ++col)
                {
                    float x = (col - (bays - 1) * .5f) * spacing;
                    if (face == 0 && level == 0 && Mathf.Abs(x) < (data.Kind == CampusBuildingKind.Library ? 7.2f : 5.5f)) continue;
                    if (face == 0 && level > 0 && Mathf.Abs(x) < 2.4f && y < firstFloor + 1.46f) continue;
                    float w = spacing * (data.Kind == CampusBuildingKind.Residence ? .62f : .78f);
                    float h = data.Kind == CampusBuildingKind.Sport ? 1.16f : 1.74f;
                    batch.Box(m.DarkTrim, rotation * new Vector3(x, y, z - .087f), new Vector3(w + .17f, h + .17f, .18f), yaw);
                    batch.Box((col * 11 + level * 7 + face * 3) % 8 == 1 ? m.BrightGlass : m.Glass,
                        rotation * new Vector3(x, y, z - .195f), new Vector3(w, h, .07f), yaw);
                    batch.Box(m.DarkTrim, rotation * new Vector3(x + w * .13f, y, z - .235f), new Vector3(.065f, h, .065f), yaw);
                    batch.Box(m.Limestone, rotation * new Vector3(x, y - h * .55f, z - .185f), new Vector3(w + .32f, .12f, .36f), yaw);
                    if (data.Kind == CampusBuildingKind.Residence && level > 0 && col % 3 == 0)
                    {
                        batch.Box(m.Curbs, rotation * new Vector3(x - 1.16f, y - .40f, z - .17f), new Vector3(.5f, .48f, .34f), yaw);
                        for (int slat = 0; slat < 5; slat++)
                            batch.Box(m.DarkTrim, rotation * new Vector3(x - 1.16f, y - .55f + slat * .066f, z - .351f), new Vector3(.40f, .018f, .035f), yaw);
                    }
                }
            }
        }

        public static void Gate(Transform parent, CampusMaterials m) => CampusLandmarkExteriors.BuildGate(parent, m);
    }
}
