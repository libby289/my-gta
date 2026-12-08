using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
            Grass = Solid("Grass · reed green", "697858");
            GrassShade = Solid("Grass · deep moss", "596D4D");
            Shore = Solid("Lake edge · reed silt", "7C8264");
            Path = Solid("Walkway · warm blue limestone", "9D9F96", .18f);
            Paving = Solid("Paving · shell stone", "BCC2B3", .26f);
            Asphalt = Solid("Drive surface · blue graphite", "36474E", .16f);
            Curbs = Solid("Curb · granite", "8F9B99", .21f);
            White = Solid("Stripe · ivory", "E4E2CE", .26f);
            Amber = Solid("Stripe · golden ochre", "D3A755");
            Ink = Solid("Signage · ink", "1F3542", .28f);
            Metal = Solid("Anodized steel", "315262", .52f, .33f);
            Glass = Solid("Glazing · petrol", "284A5E", .71f, .24f);
            BrightGlass = Solid("Glazing · pale jade", "6F9FA5", .7f, .13f);
            Wood = Solid("Cedar", "8A613E", .30f);
            WoodDark = Solid("Walnut", "634B38", .33f);
            Brick = Solid("Warm brick", "A57863", .26f);
            Limestone = Solid("Cream limestone", "D1C6AE", .30f);
            Plaster = Solid("Ivory plaster", "D5CEBA", .29f);
            Jade = Solid("Campus jade", "28685D", .34f);
            Orange = Solid("Terracotta", "AE6956", .28f);
            DarkTrim = Solid("Window frame · blue charcoal", "34464E", .43f, .20f);
            Leaf = Solid("Camphor leaves · jade", "557450", .22f);
            LeafLight = Solid("Camphor leaves · sun", "82934F", .24f);
            LeafDark = Solid("Camphor leaves · shadow", "395447", .20f);
            Trunk = Solid("Camphor bark", "675845", .15f);
            Floorwood = Solid("Oiled oak", "AD8662", .32f);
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
            Water = lakeShader ? new Material(lakeShader) { name = "Liren Lake · current and reflection" } : Solid("Lake · teal", "397D80", .83f, .28f);

            Map(Asphalt, "Asphalt", 3.8f, "C0C5CB", .72f);
            Map(Grass, "Grass", 5.3f, "87C285", .43f);
            Map(GrassShade, "Grass", 4.4f, "6FAD78", .43f);
            Map(Brick, "Brick", 2.7f, "D1C0B4", 1.0f);
            Map(Orange, "Brick", 2.7f, "CEAD9F", .75f);
            Map(Path, "Paving", 3.0f, "B5B9B2", .78f);
            Map(Paving, "Paving", 3.0f, "D9DCD4", .71f);
            Map(Curbs, "Paving", 2.6f, "A0A8AA", .64f);
            Map(Wood, "Wood", 3.1f, "B2A39A", .78f);
            Map(WoodDark, "Wood", 3.1f, "78716A", .62f);
            Map(Floorwood, "Wood", 3.4f, "DBCBBA", .61f);
            Map(Trunk, "Bark", 1.75f, "A09A83", .90f);
            Map(Limestone, "Plaster", 1.75f, "E4D3BE", .64f);
            Map(Plaster, "Plaster", 1.5f, "DFD6C3", .72f);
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
        private readonly ColorAdjustments _grade;
        private readonly Bloom _bloom;
        public int Period { get; private set; }
        public string TimeLabel => Period == 0 ? "17:26" : Period == 1 ? "18:54" : "20:15";

        public CampusLighting(Transform parent, Camera camera, Material water, Material lamp)
        {
            _water = water;
            _lamp = lamp;
            var sun = CampusGeometry.Child(parent, "Campus sunlight");
            _sun = sun.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = .78f;
            _sun.shadowNormalBias = .26f;
            _sun.shadowBias = .09f;
            RenderSettings.sun = _sun;

            var panorama = Resources.Load<Texture2D>("Surfaces/CampusClouds");
            var panoramicMaterial = Resources.Load<Material>("FeicuiSkyPanorama");
            var panoramicShader = panoramicMaterial ? panoramicMaterial.shader : Shader.Find("Skybox/Panoramic");
            if (panorama && panoramicShader)
            {
                _panoramic = true;
                _sky = new Material(panoramicShader) { name = "Feicui Campus · sky panorama" };
                _sky.SetTexture("_MainTex", panorama);
                _sky.SetFloat("_Rotation", 138f);
            }
            else
            {
                var skyTemplate = Resources.Load<Material>("FeicuiSky");
                var skyShader = skyTemplate ? skyTemplate.shader : Shader.Find("Skybox/Procedural");
                if (skyShader)
                {
                    _sky = new Material(skyShader) { name = "Feicui Campus · procedural sky" };
                    _sky.SetFloat("_SunSize", .039f);
                    _sky.SetFloat("_SunSizeConvergence", 8);
                    _sky.SetFloat("_AtmosphereThickness", .95f);
                    _sky.SetColor("_GroundColor", CampusMaterials.Paint("77868D"));
                }
            }
            if (_sky) RenderSettings.skybox = _sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 72f;
            RenderSettings.fogEndDistance = 740f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = .86f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 1450;
            camera.nearClipPlane = .09f;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            var volume = CampusGeometry.Child(parent, "Campus color grading").AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Feicui Campus · warm highlights, neutral surfaces";
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
            _grade = profile.Add<ColorAdjustments>(true);
            _grade.contrast.value = 6;
            _grade.saturation.value = -4;
            _bloom = profile.Add<Bloom>(true);
            _bloom.threshold.value = 1.18f;
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = .11f;
            vignette.smoothness.value = .29f;
            volume.sharedProfile = profile;
            SetPeriod(0);
        }

        public void Toggle() => SetPeriod((Period + 1) % 3);

        private void SetPeriod(int period)
        {
            Period = period;
            bool evening = period == 1;
            bool night = period == 2;
            _sun.transform.rotation = Quaternion.Euler(night ? 36 : evening ? 12 : 25, -48, 0);
            _sun.color = CampusMaterials.Paint(night ? "A1C7EE" : evening ? "F9B78C" : "FFDABD");
            _sun.intensity = night ? .25f : evening ? .94f : 1.85f;
            RenderSettings.ambientSkyColor = CampusMaterials.Paint(night ? "6F8AA9" : evening ? "8D9FBB" : "B3C7E3");
            RenderSettings.ambientEquatorColor = CampusMaterials.Paint(night ? "42617A" : evening ? "70829B" : "819FAF");
            RenderSettings.ambientGroundColor = CampusMaterials.Paint(night ? "333F50" : evening ? "526276" : "75867B");
            RenderSettings.fogColor = CampusMaterials.Paint(night ? "223650" : evening ? "697C9B" : "A3B8C3");
            if (_sky)
            {
                _sky.SetFloat("_Exposure", _panoramic ? (night ? .17f : evening ? .32f : .78f) : (night ? .20f : evening ? .49f : 1.04f));
                _sky.SetColor(_panoramic ? "_Tint" : "_SkyTint", CampusMaterials.Paint(_panoramic
                    ? (night ? "5A7DAC" : evening ? "8C92AD" : "858585")
                    : (night ? "526A8F" : evening ? "8C9FBF" : "B6CCD9")));
            }
            if (_water.HasProperty("_ReflectedSky")) _water.SetColor("_ReflectedSky", CampusMaterials.Paint(night ? "344D70" : evening ? "6C8CA9" : "879E9D"));
            if (_water.HasProperty("_DeepColor")) _water.SetColor("_DeepColor", CampusMaterials.Paint(night ? "14303F" : evening ? "2A5261" : "365950"));
            _lamp.SetColor("_EmissionColor", CampusMaterials.Paint("FFDAA4") * (night ? 2.8f : evening ? 1.65f : .68f));
            _grade.postExposure.value = night ? .17f : .00f;
            _bloom.intensity.value = night ? .43f : evening ? .36f : .18f;
            DynamicGI.UpdateEnvironment();
        }
    }
}

