using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        // The survey establishes the ten-storey envelope. Room groupings are game
        // layouts, not claims about actual occupants or the allocation of rooms.
        private static void ResidenceThirteen(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            int group = (floor - 2) / 2;
            bool study = floor == 10;
            int hand = floor % 2 == 0 ? 1 : -1;
            var (area, colour) = group switch
            {
                0 => ("橙色区", m.Solid("Residence · persimmon", "B65E36")),
                1 => ("青色区", m.Jade),
                2 => ("蓝色区", m.BookBlue),
                3 => ("绿色区", m.BookGreen),
                _ => ("公共自习室", m.Ink)
            };
            b.Box(study ? m.Floorwood : m.Paving, new Vector3(0, -.04f, 0), new Vector3(RoomDeckWidth, .08f, RoomDeckDepth));
            b.Box(m.Ink, new Vector3(0, 3.37f, 8.94f), new Vector3(11.72f, .96f, .143f));
            b.Box(colour, new Vector3(0, 2.83f, 8.916f), new Vector3(11.72f, .12f, .17f));
            CampusArchitecture.Sign(root, "Residence floor", $"13 号公寓     {floor}F   ·   {area}",
                new Vector3(0, 3.38f, 8.844f), .73f, CampusMaterials.Paint("FFF1D8"), chinese: true);
            // Number is legible from the cross-aisle even when the lounge is behind a partition.
            b.Box(colour, new Vector3(8.03f, 2.05f, -8.97f), new Vector3(5.49f, 1.17f, .158f));
            CampusArchitecture.Sign(root, "Landing directory", study ? "10F   公共自习室" : $"{floor:00}F   {area}",
                new Vector3(8.03f, 2.06f, -8.854f), .71f, CampusMaterials.Paint("FFF7DE"), 180, true);

            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(colour, new Vector3(side * 1.64f, .004f, .62f), new Vector3(.074f, .006f, 11.69f));
                b.Box(m.White, new Vector3(side * 1.72f, .004f, .62f), new Vector3(.034f, .006f, 11.69f));
                for (int row = -1; row <= 1; ++row)
                {
                    var lamp = new Vector3(side * 5.88f, 4.438f, row * 5.47f);
                    b.Box(m.Metal, lamp, new Vector3(3.65f, .181f, .48f));
                    b.Box(m.White, lamp + Vector3.down * .09f, new Vector3(3.51f, .046f, .411f));
                    b.Box(m.Lamp, lamp + Vector3.down * .118f, new Vector3(3.39f, .022f, .22f));
                }
                PointLight(root, new Vector3(side * 5.76f, 3.71f, .24f), 9.4f, 12.8f, "FFF6E9");
                if (!study)
                {
                    // Stagger the bays within each pair.
                    float x = side * (6.58f + hand * side * .36f);
                    float z = hand * side * .26f;
                    DormitoryBay(root, b, m, new Vector3(x, 0, z), colour, side, floor);
                }
            }
            if (study) ResidenceUpper(root, b, m, 3);
        }

        private static void DormitoryBay(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p,
            Material colour, int side, int floor)
        {
            // Two pairs of loft beds face an open aisle. Leave both ends open to the
            // central route and windows, with the common area beyond the headboard.
            var partition = p + new Vector3(0, 1.31f, 3.02f);
            SolidBox(root, b, m.Plaster, "Residence bay divider", partition, new Vector3(6.29f, 2.62f, .19f));
            b.Box(colour, partition + Vector3.up * 1.27f, new Vector3(6.33f, .129f, .23f));
            for (int i = -3; i <= 3; ++i)
                b.Box(m.Floorwood, partition + new Vector3(.15f * i, 0, .118f), new Vector3(.08f, 2.56f, .058f));
            var chair = m.Solid("Residence · blue desk chair", "579AC0", .32f);
            for (int row = -1; row <= 1; row += 2)
                for (int col = -1; col <= 1; col += 2)
                {
                    var bed = p + new Vector3(col * 1.506f, 0, row * 2.252f);
                    int variant = floor + (row > 0 ? 1 : 0) + (col == side ? 2 : 0);
                    LoftDesk(root, b, m, bed, -row, col, variant, variant % 3 == 0 ? m.Carpet : colour, chair);
                }
        }

        // A batched steel frame, desk, storage column and ladder share one solid
        // footprint. The chair projects into the bay and has its own smaller collider.
        private static void LoftDesk(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p,
            int front, int end, int variant, Material bedding, Material chair)
        {
            Vector3 At(float x, float y, float z) => p + new Vector3(x * end, y, z * front);
            void Part(Material finish, float x, float y, float z, float w, float h, float d) =>
                b.Box(finish, At(x, y, z), new Vector3(w, h, d));
            CampusGeometry.Collider(root, "Loft bed and desk", At(0, 1.115f, .066f), new Vector3(2.332f, 2.23f, 1.18f));
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Part(m.White, i * 1.126f, 1.104f, j * .487f, .058f, 2.208f, .058f);
            Part(m.White, 0, 1.748f, 0, 2.33f, .124f, 1.055f);
            Part(m.Awning, 0, 1.858f, 0, 2.21f, .102f, .939f);
            Part(bedding, -.29f, 1.954f, 0, 1.60f, .10f, .951f);
            Part(m.White, .782f, 1.974f, -.038f, .434f, .131f, .745f);
            Part(m.Metal, .227f, 2.198f, .508f, 1.846f, .043f, .043f);
            for (int bar = 0; bar < 4; ++bar)
                Part(m.White, -.692f + bar * .46f, 1.977f, .508f, .029f, .431f, .032f);
            for (int s = -1; s <= 1; s += 2)
                Part(m.White, -.897f + .184f * s, .956f, .584f, .041f, 1.905f, .045f);
            for (int rung = 0; rung < 5; ++rung)
                Part(chair, -.897f, .298f * (rung + 1), .586f, .39f, .046f, .141f);

            Part(m.White, .846f, .841f, -.061f, .519f, 1.68f, .78f);
            Part(m.BrightGlass, .846f, .831f, .343f, .447f, 1.53f, .046f);
            Part(m.Metal, .713f, .851f, .387f, .042f, .194f, .046f);
            Part(m.Awning, -.039f, .79f, -.047f, 1.33f, .068f, .781f);
            Part(m.White, -.67f, .393f, -.051f, .057f, .786f, .734f);
            Part(m.White, -.045f, 1.223f, -.461f, 1.33f, .91f, .039f);
            Part(chair, -.023f, .704f, .245f, 1.18f, .099f, .168f);
            for (int tier = 0; tier < 2; ++tier)
                Part(m.White, -.035f, 1.166f + tier * .315f, -.334f, 1.32f, .041f, .244f);
            for (int i = 0; i < 4; ++i)
            {
                float h = .166f + (variant + i) % 4 * .024f;
                Part(i % 2 == 0 ? bedding : m.BookGold, -.481f + i * .092f, 1.188f + h / 2, -.319f, .077f, h, .17f);
            }
            if (variant % 2 == 0) Part(m.White, .09f, .839f, .057f, .352f, .029f, .248f);
            else Part(m.BookBlue, .25f, .862f, -.04f, .269f, .073f, .326f);

            CampusGeometry.Collider(root, "Dormitory chair", At(-.06f, .443f, .83f), new Vector3(.448f, .886f, .49f));
            for (int s = -1; s <= 1; s += 2)
                Part(m.Metal, -.06f + s * .179f, .231f, .80f, .034f, .461f, .37f);
            Part(chair, -.06f, .474f, .80f, .448f, .063f, .434f);
            Part(chair, -.06f, .679f, 1.026f, .416f, .419f, .057f);
        }

    }
}
