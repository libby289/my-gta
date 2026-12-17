using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    public sealed class CampusMaterials
    {
        private readonly Dictionary<string, Material> _palettes = new Dictionary<string, Material>();
        public readonly Material Grass, GrassShade, Shore, Path, Paving, Asphalt, Curbs, White, Amber, Ink, Metal, Glass, BrightGlass,
            Wood, WoodDark, Brick, Limestone, Plaster, Jade, Orange, DarkTrim, Leaf, LeafLight, LeafDark, Trunk, Floorwood, Carpet,
            Sport, CourtRed, Awning, BookRed, BookGreen, BookGold, BookBlue, RoadReflector, Lamp, Water;

        public static Color Paint(string hex) => CampusGeometry.Html(hex);

        public CampusMaterials()
        {
            Grass = Solid("Grass · reed green", "697858", .13f);
            GrassShade = Solid("Grass · deep moss", "596D4D", .12f);
            Shore = Solid("Lake edge · reed silt", "7C8264");
            Path = Solid("Walkway · warm blue limestone", "9D9F96", .18f);
            Paving = Solid("Paving · shell stone", "BCC2B3", .31f);
            Asphalt = Solid("Drive surface · blue graphite", "36474E", .16f);
            Curbs = Solid("Curb · granite", "8F9B99", .30f);
            White = Solid("Stripe · ivory", "E4E2CE", .26f);
            Amber = Solid("Stripe · golden ochre", "D3A755");
            Ink = Solid("Signage · ink", "1F3542", .28f);
            Metal = Solid("Anodized steel", "385869", .56f, .56f);
            Glass = Solid("Glazing · petrol", "284A5E", .78f, .18f);
            BrightGlass = Solid("Glazing · pale jade", "6F9FA5", .75f, .09f);
            Wood = Solid("Cedar", "8A613E", .26f);
            WoodDark = Solid("Walnut", "634B38", .33f);
            Brick = Solid("Warm brick", "A57863", .26f);
            Limestone = Solid("Cream limestone", "D1C6AE", .30f);
            Plaster = Solid("Ivory plaster", "D5CEBA", .17f);
            Jade = Solid("Campus jade", "28685D", .34f);
            Orange = Solid("Terracotta", "AE6956", .28f);
            DarkTrim = Solid("Window frame · blue charcoal", "34464E", .43f, .20f);
            Leaf = Solid("Camphor leaves · jade", "557450", .22f);
            LeafLight = Solid("Camphor leaves · sun", "82934F", .24f);
            LeafDark = Solid("Camphor leaves · shadow", "395447", .20f);
            Trunk = Solid("Camphor bark", "675845", .15f);
            Floorwood = Solid("Oiled oak", "AD8662", .4f);
            Carpet = Solid("Woven carpet · blue green", "4F7374", .12f);
            Sport = Solid("Indoor sports floor", "4E867A", .43f);
            CourtRed = Solid("Track · terracotta", "A76D62", .16f);
            Awning = Solid("Canvas · flax", "DBC5A0", .11f);
            BookRed = Solid("Book · red", "A65E4E");
            BookGreen = Solid("Book · green", "617E56");
            BookGold = Solid("Book · ochre", "C39352");
            BookBlue = Solid("Book · slate", "557D90");
            RoadReflector = Emission("Guide light · jade", "72D6C4", 1.5f);
            Lamp = Emission("Light · honey", "FFD395", 1.8f);

            Shader lakeShader = Resources.Load<Shader>("LakeWater");
            if (!lakeShader) lakeShader = Shader.Find("FeicuiCampus/LakeWater");
            if (!lakeShader) Debug.LogError("LakeWater shader missing. Liren Lake will use a flat Lit surface.");
            Water = lakeShader ? new Material(lakeShader) { name = "Liren Lake · current and reflection" } : Solid("Lake · teal", "397D80", .83f, .28f);

            Map(Asphalt, "Asphalt", 3.8f, "C0C5CB", .72f);
            Map(Grass, "Grass", 4.6f, "92BD83", .52f);
            Map(GrassShade, "Grass", 3.9f, "769E72", .46f);
            Map(Brick, "Brick", 2.7f, "D1C0B4", .79f);
            Map(Orange, "Brick", 2.7f, "CEAD9F", .75f);
            Map(Path, "Paving", 3.0f, "B5B9B2", .78f);
            Map(Paving, "Paving", 3.0f, "D9DCD4", .71f);
            Map(Curbs, "Paving", 2.6f, "A0A8AA", .64f);
            Map(Wood, "Wood", 3.1f, "B2A39A", .78f);
            Map(WoodDark, "Wood", 3.1f, "78716A", .62f);
            Map(Floorwood, "Wood", 2.8f, "DBCBBA", .55f);
            Map(Trunk, "Bark", 1.75f, "A09A83", .90f);
            Map(Limestone, "Plaster", 1.75f, "E4D3BE", .59f);
            Map(Plaster, "Plaster", 1.5f, "DFD6C3", .37f);
        }

        private static void Map(Material material, string asset, float tileMeters, string tint, float bump)
        {
            string resource = "Surfaces/" + asset;
            var albedo = Resources.Load<Texture2D>(resource + "_Color");
            if (!albedo) return;
            material.color = Paint(tint);
            material.SetTexture("_BaseMap", albedo);
            material.SetTextureScale("_BaseMap", Vector2.one / tileMeters);
            var normal = Resources.Load<Texture2D>(resource + "_Normal");
            if (normal)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", bump);
                material.EnableKeyword("_NORMALMAP");
            }
        }

        public Material Solid(string name, string hex, float smoothness = .22f, float metallic = 0)
        {
            if (_palettes.TryGetValue(name, out var existing)) return existing;
            var mat = NewLitMaterial();
            mat.name = name;
            mat.color = Paint(hex);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            _palettes.Add(name, mat);
            return mat;
        }

        public Material Emission(string name, string hex, float energy)
        {
            var mat = Solid(name, hex, .2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Paint(hex) * energy);
            return mat;
        }

        internal static Material NewLitMaterial()
        {
            var template = Resources.Load<Material>("FeicuiLit");
            if (template) return new Material(template);
            var pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline && pipeline.defaultMaterial) return new Material(pipeline.defaultMaterial);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new System.InvalidOperationException("The Feicui campus lit material could not be loaded.");
            return new Material(shader);
        }
    }

    public sealed class CampusLighting
    {
        private readonly Light _sun;
        private readonly Material _sky, _water, _lamp;
        private readonly bool _panoramic;
        private readonly CampusRuntimeVisualQuality _quality;

        public int Period { get; private set; }
        public string TimeLabel => Period == 0 ? "17:26" : Period == 1 ? "18:54" : "20:15";

        public CampusLighting(Transform parent, Camera camera, Material water, Material lamp)
        {
            _water = water;
            _lamp = lamp;
            var rig = CampusGeometry.Child(parent, "Campus sunlight and color grading");
            _sun = rig.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowNormalBias = .36f;
            _sun.shadowBias = .12f;
            RenderSettings.sun = _sun;

            var panorama = Resources.Load<Texture2D>("Surfaces/CampusClouds");
            var skyShader = Resources.Load<Shader>("CampusSky");
            _panoramic = panorama && skyShader && skyShader.isSupported;
            if (_panoramic)
            {
                _sky = new Material(skyShader) { name = "Campus · clouds and aerial perspective" };
                _sky.SetTexture("_Clouds", panorama);
            }
            else
            {
                Debug.LogError("CampusSky shader or CampusClouds panorama missing or unsupported. Using procedural sky.");
                var template = Resources.Load<Material>("FeicuiSky");
                var procedural = template ? template.shader : Shader.Find("Skybox/Procedural");
                if (procedural)
                {
                    _sky = new Material(procedural) { name = "Campus · procedural sky" };
                    _sky.SetFloat("_SunSize", .036f);
                    _sky.SetFloat("_SunSizeConvergence", 8f);
                    _sky.SetFloat("_AtmosphereThickness", .95f);
                    _sky.SetColor("_GroundColor", CampusMaterials.Paint("77868D"));
                }
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 1450f;
            camera.nearClipPlane = .09f;
            _quality = rig.AddComponent<CampusRuntimeVisualQuality>();
            _quality.Initialize(camera, _sun, _sky);
            SetPeriod(0);
        }

        public void Toggle() => SetPeriod((Period + 1) % 3);

        private void SetPeriod(int period)
        {
            Period = period;
            // Each row follows the same order as the clock: afternoon, blue hour, night.
            float Value(float day, float dusk, float night) => period == 0 ? day : period == 1 ? dusk : night;
            Color Tint(string day, string dusk, string night) =>
                CampusMaterials.Paint(period == 0 ? day : period == 1 ? dusk : night);

            _sun.transform.rotation = Quaternion.Euler(Value(29f, 10f, 35f), Value(64f, 83f, -112f), 0);
            _sun.color = Tint("FFF0D9", "FFBB88", "B5D0FF");
            _sun.intensity = Value(1.68f, .98f, .21f);
            _sun.shadowStrength = Value(.87f, .81f, .56f);
            RenderSettings.ambientSkyColor = Tint("ADC5E2", "91A4CB", "6985A9");
            RenderSettings.ambientEquatorColor = Tint("859BA9", "797F98", "445B77");
            RenderSettings.ambientGroundColor = Tint("707C6C", "5D595D", "303B49");
            RenderSettings.reflectionIntensity = Value(.84f, .72f, .59f);

            // Keep the foreground clear. Bring successive shorelines into the horizon sooner at dusk.
            Color horizon = Tint("A6BCC9", "968D9D", "273B56");
            RenderSettings.fogColor = horizon;
            RenderSettings.fogStartDistance = Value(58f, 39f, 28f);
            RenderSettings.fogEndDistance = Value(1060f, 825f, 660f);
            if (_panoramic)
            {
                _sky.SetColor("_Horizon", horizon);
                _sky.SetColor("_CloudTint", Tint("FFF9F5", "A4C2EE", "809EDD"));
                _sky.SetFloat("_Exposure", Value(1.04f, .46f, .087f));
                _sky.SetVector("_LightDirection", -_sun.transform.forward);
                _sky.SetColor("_LightTint", Tint("FFF1D6", "FFBD7A", "CBDEFF"));
                _sky.SetFloat("_Halo", Value(.54f, .86f, .046f));
                _sky.SetFloat("_Disc", Value(8f, 4.6f, 1.85f));
            }
            else if (_sky)
            {
                _sky.SetFloat("_Exposure", Value(1.04f, .49f, .20f));
                _sky.SetColor("_SkyTint", Tint("B6CCD9", "8C9FBF", "526A8F"));
            }

            if (_water.HasProperty("_LakeReflectionAmount"))
            {
                _water.SetColor("_ReflectedSky", Tint("8FAFB9", "818BA8", "304869"));
                _water.SetColor("_DeepColor", Tint("315951", "254453", "102636"));
                _water.SetColor("_ShallowColor", Tint("597956", "3F5D50", "203E43"));
                _water.SetColor("_SunTint", Tint("FFF1CB", "FFD296", "CDE6FF"));
            }
            _lamp.SetColor("_EmissionColor", Tint("FFE6BE", "FFDBAD", "FFD598").linear * Value(.22f, 1.68f, 3.05f));
            _quality.SetPeriod(period);
            DynamicGI.UpdateEnvironment();
        }
    }
}
