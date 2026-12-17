// West of Huancui Road. Ring coordinates © OpenStreetMap contributors, ODbL 1.0.
// See Art/Rebuild/JadeLake/shore.py and README.md. The campus lake is a separate feature.
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    internal static class CampusJadeLake
    {
        private const string Group = "翡翠湖风景区 · 环翠路西侧";
        private const string Folder = "Rebuild/JadeLake/";

        // X east, Z north in metres. Close each array from the last point to the first.
        // BEGIN surveyed rings
        internal static readonly Vector2[] Outer =
        {
            new Vector2(-589.9330f, 983.7644f), new Vector2(-582.0490f, 981.3404f), new Vector2(-577.4736f, 978.6939f),
            new Vector2(-574.4391f, 976.0364f), new Vector2(-565.9689f, 966.1956f), new Vector2(-560.5049f, 957.1554f),
            new Vector2(-558.8033f, 950.7728f), new Vector2(-558.2267f, 944.8906f), new Vector2(-562.0931f, 919.6605f),
            new Vector2(-563.3976f, 915.2460f), new Vector2(-564.7116f, 912.5440f), new Vector2(-584.1665f, 909.2526f),
            new Vector2(-584.5352f, 876.9171f), new Vector2(-589.5738f, 876.9060f), new Vector2(-589.7629f, 870.8459f),
            new Vector2(-579.3453f, 870.5123f), new Vector2(-574.9684f, 859.0592f), new Vector2(-548.9341f, 835.2968f),
            new Vector2(-546.3250f, 828.1359f), new Vector2(-545.5120f, 821.7866f), new Vector2(-545.8334f, 809.4440f),
            new Vector2(-546.8638f, 801.3935f), new Vector2(-554.1050f, 784.0359f), new Vector2(-558.0187f, 771.4153f),
            new Vector2(-559.4367f, 759.0838f), new Vector2(-558.7182f, 743.9279f), new Vector2(-550.0023f, 714.7281f),
            new Vector2(-547.6957f, 703.9199f), new Vector2(-546.7787f, 688.1747f), new Vector2(-546.8922f, 668.4154f),
            new Vector2(-547.6106f, 663.3449f), new Vector2(-548.7639f, 657.4849f), new Vector2(-560.3820f, 637.7144f),
            new Vector2(-568.6442f, 629.5194f), new Vector2(-576.7835f, 623.7595f), new Vector2(-589.9708f, 624.6602f),
            new Vector2(-601.0690f, 631.3763f), new Vector2(-615.2962f, 629.8418f), new Vector2(-630.1852f, 620.0678f),
            new Vector2(-645.8115f, 608.5035f), new Vector2(-651.5969f, 599.3744f), new Vector2(-658.2993f, 584.5855f),
            new Vector2(-655.2458f, 568.7735f), new Vector2(-658.3182f, 560.1671f), new Vector2(-665.0206f, 552.2388f),
            new Vector2(-672.4036f, 538.2505f), new Vector2(-685.4586f, 523.6840f), new Vector2(-694.3541f, 511.0300f),
            new Vector2(-705.1498f, 496.6969f), new Vector2(-708.4206f, 491.3929f), new Vector2(-714.1588f, 481.6078f),
            new Vector2(-723.3190f, 450.9624f), new Vector2(-725.5784f, 435.9178f), new Vector2(-726.0983f, 431.0252f),
            new Vector2(-726.8829f, 427.2890f), new Vector2(-737.2910f, 404.0493f), new Vector2(-748.5783f, 393.2189f),
            new Vector2(-754.1273f, 384.5790f), new Vector2(-764.9325f, 358.7484f), new Vector2(-766.2087f, 354.9344f),
            new Vector2(-766.5868f, 351.6097f), new Vector2(-766.7853f, 349.8751f), new Vector2(-765.7076f, 342.5473f),
            new Vector2(-760.3003f, 321.7761f), new Vector2(-755.5548f, 315.1489f), new Vector2(-745.4776f, 306.0198f),
            new Vector2(-732.6305f, 306.7536f), new Vector2(-686.0920f, 325.3677f), new Vector2(-669.8134f, 331.0609f),
            new Vector2(-667.8660f, 330.6050f), new Vector2(-666.0510f, 328.5479f), new Vector2(-661.9104f, 317.6952f),
            new Vector2(-659.3202f, 308.2548f), new Vector2(-660.6720f, 303.6068f), new Vector2(-667.6864f, 286.4828f),
            new Vector2(-673.7081f, 286.8497f), new Vector2(-708.7893f, 290.7416f), new Vector2(-749.5708f, 286.5050f),
            new Vector2(-755.3657f, 285.5376f), new Vector2(-761.6616f, 281.7014f), new Vector2(-765.5753f, 278.5880f),
            new Vector2(-767.5510f, 275.4856f), new Vector2(-788.4995f, 227.0713f), new Vector2(-805.3737f, 201.5076f),
            new Vector2(-809.6655f, 190.3881f), new Vector2(-811.6128f, 177.4116f), new Vector2(-797.0642f, 97.6070f),
            new Vector2(-795.1830f, 73.1107f), new Vector2(-801.2142f, 46.9021f), new Vector2(-819.5063f, 23.2175f),
            new Vector2(-827.2297f, 3.2135f), new Vector2(-828.0616f, -8.4286f), new Vector2(-826.5680f, -19.5926f),
            new Vector2(-823.1648f, -32.7803f), new Vector2(-818.6745f, -42.4543f), new Vector2(-811.3009f, -51.4388f),
            new Vector2(-800.2783f, -59.2781f), new Vector2(-782.9315f, -66.5613f), new Vector2(-767.8346f, -67.4620f),
            new Vector2(-756.3394f, -66.0387f), new Vector2(-736.0148f, -60.6124f), new Vector2(-732.1673f, -61.7021f),
            new Vector2(-727.8944f, -64.7822f), new Vector2(-726.4103f, -69.8861f), new Vector2(-726.4670f, -75.7238f),
            new Vector2(-728.1591f, -80.8721f), new Vector2(-753.4467f, -110.4389f), new Vector2(-755.9140f, -116.0209f),
            new Vector2(-756.7459f, -121.8364f), new Vector2(-753.4183f, -142.2073f), new Vector2(-738.4916f, -171.1625f),
            new Vector2(-740.7415f, -178.6348f), new Vector2(-742.2729f, -184.2724f), new Vector2(-742.7172f, -189.0760f),
            new Vector2(-742.1027f, -191.7669f), new Vector2(-740.1648f, -195.0805f), new Vector2(-730.1916f, -201.2407f),
            new Vector2(-735.7785f, -246.6861f), new Vector2(-736.7522f, -250.1443f), new Vector2(-738.1796f, -253.0131f),
            new Vector2(-744.1919f, -262.5870f), new Vector2(-747.2548f, -274.1958f), new Vector2(-747.4911f, -289.7519f),
            new Vector2(-745.9408f, -311.7797f), new Vector2(-743.5869f, -340.9016f), new Vector2(-737.6313f, -354.1783f),
            new Vector2(-729.3881f, -362.2955f), new Vector2(-710.1979f, -372.8813f), new Vector2(-692.2082f, -378.5300f),
            new Vector2(-681.0439f, -381.8770f), new Vector2(-669.2556f, -380.5538f), new Vector2(-659.6038f, -376.8510f),
            new Vector2(-632.8888f, -370.8020f), new Vector2(-633.7963f, -362.3178f), new Vector2(-630.4026f, -357.5030f),
            new Vector2(-622.6981f, -355.4348f), new Vector2(-617.9337f, -354.1783f), new Vector2(-588.4205f, -339.2115f),
            new Vector2(-585.9248f, -324.6672f), new Vector2(-590.9162f, -314.2704f), new Vector2(-599.6416f, -313.8590f),
            new Vector2(-600.0575f, -294.7335f), new Vector2(-588.0045f, -293.4881f), new Vector2(-557.6689f, -349.5971f),
            new Vector2(-565.5624f, -368.7226f), new Vector2(-558.5008f, -382.0215f), new Vector2(-570.9697f, -388.2596f),
            new Vector2(-566.3943f, -415.6914f), new Vector2(-572.6335f, -419.4275f), new Vector2(-560.9870f, -442.2892f),
            new Vector2(-550.5978f, -443.1232f), new Vector2(-556.7992f, -513.4207f), new Vector2(-533.1471f, -538.7175f),
            new Vector2(-522.5972f, -545.8563f), new Vector2(-511.2154f, -548.8363f), new Vector2(-499.5122f, -549.3478f),
            new Vector2(-473.6196f, -547.6020f), new Vector2(-459.9974f, -553.2618f), new Vector2(-444.2955f, -558.6548f),
            new Vector2(-437.0637f, -562.4354f), new Vector2(-432.5640f, -567.3947f), new Vector2(-411.5682f, -624.8492f),
            new Vector2(-405.4236f, -643.6300f), new Vector2(-405.1116f, -669.8164f), new Vector2(-400.1486f, -678.3673f),
            new Vector2(-416.2949f, -684.9390f), new Vector2(-421.3429f, -689.1755f), new Vector2(-445.9593f, -711.1365f),
            new Vector2(-591.7764f, -761.7191f), new Vector2(-598.2330f, -763.6428f), new Vector2(-601.0690f, -763.2870f),
            new Vector2(-603.2811f, -763.8985f), new Vector2(-610.4183f, -768.1907f), new Vector2(-627.0939f, -773.9061f),
            new Vector2(-630.6011f, -774.2174f), new Vector2(-634.5620f, -773.4724f), new Vector2(-637.9936f, -772.0380f),
            new Vector2(-640.6878f, -770.1032f), new Vector2(-643.2685f, -767.3789f), new Vector2(-644.6203f, -765.7777f),
            new Vector2(-646.0856f, -762.5753f), new Vector2(-647.1538f, -760.5516f), new Vector2(-649.1012f, -758.2165f),
            new Vector2(-650.8784f, -756.8043f), new Vector2(-653.9602f, -755.4811f), new Vector2(-658.5545f, -754.5470f),
            new Vector2(-660.9556f, -754.6137f), new Vector2(-664.3305f, -755.1920f), new Vector2(-668.2914f, -757.1824f),
            new Vector2(-670.2860f, -758.8948f), new Vector2(-673.1220f, -762.5086f), new Vector2(-674.4928f, -766.7896f),
            new Vector2(-674.8993f, -771.5043f), new Vector2(-673.6325f, -777.0529f), new Vector2(-669.8985f, -781.6675f),
            new Vector2(-656.4559f, -788.0501f), new Vector2(-671.5717f, -790.2184f), new Vector2(-676.4685f, -798.9361f),
            new Vector2(-688.1717f, -797.2348f), new Vector2(-695.1955f, -805.1074f), new Vector2(-704.7717f, -799.1585f),
            new Vector2(-875.3942f, -859.2038f), new Vector2(-890.8220f, -841.6016f), new Vector2(-927.8317f, -820.1632f),
            new Vector2(-933.0310f, -810.4225f), new Vector2(-920.1556f, -787.6831f), new Vector2(-940.1777f, -768.8578f),
            new Vector2(-964.1985f, -772.1047f), new Vector2(-979.7870f, -759.7732f), new Vector2(-995.3755f, -768.2129f),
            new Vector2(-1021.9960f, -743.5276f), new Vector2(-1013.5542f, -727.2931f), new Vector2(-979.1347f, -713.0046f),
            new Vector2(-946.6721f, -702.6190f), new Vector2(-911.6004f, -707.1668f), new Vector2(-907.0533f, -701.3180f),
            new Vector2(-907.7056f, -672.0959f), new Vector2(-919.3899f, -651.9585f), new Vector2(-946.5019f, -627.8181f),
            new Vector2(-952.7128f, -606.0350f), new Vector2(-955.1139f, -572.7321f), new Vector2(-986.2814f, -543.4989f),
            new Vector2(-1014.2065f, -533.7582f), new Vector2(-1079.8785f, -474.5803f), new Vector2(-1089.1711f, -468.4534f),
            new Vector2(-1134.6982f, -453.0640f), new Vector2(-1159.2578f, -441.9779f), new Vector2(-1191.3140f, -431.8369f),
            new Vector2(-1194.8495f, -429.8576f), new Vector2(-1197.0805f, -428.0785f), new Vector2(-1198.6025f, -426.3883f),
            new Vector2(-1199.3115f, -424.8205f), new Vector2(-1202.5350f, -415.5691f), new Vector2(-1204.7660f, -406.6290f),
            new Vector2(-1205.1536f, -401.3917f), new Vector2(-1204.6053f, -398.4673f), new Vector2(-1203.5087f, -395.7541f),
            new Vector2(-1200.5877f, -393.7526f), new Vector2(-1197.5626f, -392.0958f), new Vector2(-1179.2610f, -385.5575f),
            new Vector2(-1143.0360f, -372.7924f), new Vector2(-1132.9399f, -368.3668f), new Vector2(-1125.8783f, -363.7188f),
            new Vector2(-1122.4751f, -360.0494f), new Vector2(-1105.4213f, -337.8215f), new Vector2(-1091.0334f, -316.1941f),
            new Vector2(-1090.0975f, -313.7478f), new Vector2(-1089.5398f, -311.0124f), new Vector2(-1093.6331f, -293.0099f),
            new Vector2(-1096.9984f, -287.5392f), new Vector2(-1123.3070f, -260.3520f), new Vector2(-1162.9068f, -232.9869f),
            new Vector2(-1177.8997f, -227.4049f), new Vector2(-1264.8795f, -214.2394f), new Vector2(-1292.7951f, -199.9620f),
            new Vector2(-1403.2002f, -211.6486f), new Vector2(-1415.4233f, -207.0562f), new Vector2(-1421.3789f, -202.5528f),
            new Vector2(-1428.6485f, -179.9691f), new Vector2(-1430.0759f, -173.4753f), new Vector2(-1431.5506f, -162.2557f),
            new Vector2(-1429.4520f, -160.7435f), new Vector2(-1417.8906f, -156.9295f), new Vector2(-1368.1285f, -153.8494f),
            new Vector2(-1300.5941f, -140.2058f), new Vector2(-1264.4069f, -125.0165f), new Vector2(-1249.9811f, -119.7459f),
            new Vector2(-1239.3273f, -115.8430f), new Vector2(-1219.1161f, -112.7851f), new Vector2(-1200.2568f, -110.2276f),
            new Vector2(-1186.3510f, -105.5685f), new Vector2(-1162.2734f, -86.3429f), new Vector2(-1148.7647f, -74.0892f),
            new Vector2(-1141.8071f, -61.8133f), new Vector2(-1138.9711f, -45.8568f), new Vector2(-1140.5403f, -30.3118f),
            new Vector2(-1153.6709f, 16.7015f), new Vector2(-1178.0510f, 87.0212f), new Vector2(-1187.0978f, 96.2504f),
            new Vector2(-1199.9354f, 103.9673f), new Vector2(-1258.6593f, 129.0640f), new Vector2(-1279.5605f, 138.9493f),
            new Vector2(-1286.0171f, 144.8537f), new Vector2(-1289.9497f, 149.2237f), new Vector2(-1297.6730f, 167.5486f),
            new Vector2(-1300.8588f, 175.7215f), new Vector2(-1304.4038f, 182.3153f), new Vector2(-1307.7030f, 185.6067f),
            new Vector2(-1315.4358f, 191.4444f), new Vector2(-1324.9458f, 196.0034f), new Vector2(-1355.1396f, 202.0191f),
            new Vector2(-1376.4190f, 204.2430f), new Vector2(-1401.6498f, 205.8887f), new Vector2(-1410.9046f, 208.0458f),
            new Vector2(-1415.4611f, 210.7034f), new Vector2(-1419.1384f, 214.6397f), new Vector2(-1420.0271f, 221.3559f),
            new Vector2(-1417.7488f, 231.6303f), new Vector2(-1415.8487f, 237.0789f), new Vector2(-1412.1714f, 239.7364f),
            new Vector2(-1407.7283f, 241.1375f), new Vector2(-1402.7842f, 240.6260f), new Vector2(-1356.5103f, 225.5368f),
            new Vector2(-1344.9773f, 223.0016f), new Vector2(-1320.6351f, 218.9541f), new Vector2(-1302.8818f, 219.1987f),
            new Vector2(-1292.9936f, 220.7221f), new Vector2(-1263.5844f, 230.2292f), new Vector2(-1250.0190f, 237.2012f),
            new Vector2(-1243.2977f, 245.6965f), new Vector2(-1240.3860f, 257.1051f), new Vector2(-1241.1423f, 265.3446f),
            new Vector2(-1243.2598f, 283.2915f), new Vector2(-1241.5015f, 320.2082f), new Vector2(-1255.4168f, 394.1640f),
            new Vector2(-1196.9954f, 419.1607f), new Vector2(-1170.0630f, 431.2587f), new Vector2(-1161.9237f, 435.3173f),
            new Vector2(-1154.7297f, 426.4551f), new Vector2(-1150.7499f, 415.9360f), new Vector2(-1140.1905f, 377.3625f),
            new Vector2(-1134.3484f, 326.7020f), new Vector2(-1127.9202f, 309.5558f), new Vector2(-1116.8125f, 291.6422f),
            new Vector2(-1112.4262f, 286.3160f), new Vector2(-1105.0054f, 279.7889f), new Vector2(-1087.4790f, 271.1268f),
            new Vector2(-1069.3759f, 267.0682f), new Vector2(-1055.1203f, 268.3469f), new Vector2(-1043.5684f, 273.4285f),
            new Vector2(-1027.9988f, 279.7777f), new Vector2(-1009.1300f, 296.7016f), new Vector2(-988.7771f, 326.6798f),
            new Vector2(-965.5503f, 352.9996f), new Vector2(-943.3823f, 378.0519f), new Vector2(-922.2731f, 395.0981f),
            new Vector2(-900.1241f, 413.1895f), new Vector2(-885.1973f, 430.2023f), new Vector2(-879.8656f, 439.4871f),
            new Vector2(-874.0897f, 450.1062f), new Vector2(-870.3840f, 460.7142f), new Vector2(-868.3988f, 470.5105f),
            new Vector2(-867.0281f, 479.3283f), new Vector2(-867.6425f, 494.0394f), new Vector2(-870.0815f, 505.8594f),
            new Vector2(-886.2372f, 566.7276f), new Vector2(-887.5984f, 573.1435f), new Vector2(-887.1069f, 575.3340f),
            new Vector2(-886.0765f, 577.0020f), new Vector2(-883.0230f, 579.0480f), new Vector2(-867.6709f, 581.4720f),
            new Vector2(-828.6949f, 597.6731f), new Vector2(-814.3827f, 600.9311f), new Vector2(-794.6064f, 602.2655f),
            new Vector2(-769.6686f, 606.5910f), new Vector2(-755.8478f, 609.4932f), new Vector2(-742.0649f, 614.8750f),
            new Vector2(-731.5529f, 620.8462f), new Vector2(-719.7930f, 630.2977f), new Vector2(-691.4520f, 653.3373f),
            new Vector2(-670.6736f, 677.3666f), new Vector2(-668.7263f, 703.3417f), new Vector2(-636.9159f, 749.9992f),
            new Vector2(-634.4391f, 764.9104f), new Vector2(-654.1209f, 797.2459f), new Vector2(-656.2290f, 807.6760f),
            new Vector2(-657.2972f, 813.6027f), new Vector2(-657.8266f, 817.1165f), new Vector2(-657.1932f, 819.9519f),
            new Vector2(-656.0021f, 822.1536f), new Vector2(-648.7325f, 823.9883f), new Vector2(-643.9775f, 826.9350f),
            new Vector2(-641.2739f, 830.2375f), new Vector2(-638.4946f, 833.9959f), new Vector2(-636.7363f, 837.6987f),
            new Vector2(-636.3014f, 840.5008f), new Vector2(-636.1029f, 842.5801f), new Vector2(-635.8666f, 845.0486f),
            new Vector2(-637.2657f, 849.9412f), new Vector2(-639.3359f, 856.0569f), new Vector2(-639.8653f, 857.3023f),
            new Vector2(-644.4407f, 861.5389f), new Vector2(-648.1086f, 877.0728f), new Vector2(-648.5907f, 891.0055f),
            new Vector2(-634.6471f, 955.8545f), new Vector2(-630.0150f, 967.6189f), new Vector2(-628.8711f, 970.8547f),
            new Vector2(-626.8481f, 972.9007f), new Vector2(-617.3570f, 978.5938f), new Vector2(-609.3501f, 983.0861f),
            new Vector2(-604.4344f, 984.5094f), new Vector2(-596.5692f, 984.7763f),
        };
        internal static readonly Vector2[] Island =
        {
            new Vector2(-1040.9593f, -248.4986f), new Vector2(-1040.1841f, -255.2704f), new Vector2(-1037.6506f, -266.5567f),
            new Vector2(-1033.5668f, -276.1639f), new Vector2(-1026.0231f, -283.6807f), new Vector2(-1014.7831f, -291.3865f),
            new Vector2(-1003.6093f, -295.2561f), new Vector2(-993.5605f, -297.7135f), new Vector2(-989.5333f, -297.4466f),
            new Vector2(-985.5062f, -296.2902f), new Vector2(-981.5075f, -294.6223f), new Vector2(-976.3555f, -291.9536f),
            new Vector2(-953.5163f, -264.6552f), new Vector2(-950.8410f, -260.3297f), new Vector2(-949.8200f, -256.6269f),
            new Vector2(-949.7917f, -251.1895f), new Vector2(-951.1341f, -240.0478f), new Vector2(-946.8328f, -233.4650f),
            new Vector2(-945.2730f, -230.9409f), new Vector2(-941.6051f, -228.4168f), new Vector2(-932.9270f, -226.7933f),
            new Vector2(-925.1091f, -221.7673f), new Vector2(-921.1009f, -211.5930f), new Vector2(-920.0989f, -202.8308f),
            new Vector2(-921.3940f, -195.0471f), new Vector2(-926.2246f, -187.7861f), new Vector2(-950.7276f, -172.1966f),
            new Vector2(-953.1003f, -171.0957f), new Vector2(-955.7851f, -170.8622f), new Vector2(-957.8932f, -171.3293f),
            new Vector2(-960.4077f, -171.9519f), new Vector2(-964.5105f, -173.2529f), new Vector2(-967.9042f, -175.4768f),
            new Vector2(-970.0879f, -177.0113f), new Vector2(-972.6309f, -179.9913f), new Vector2(-974.3230f, -183.5607f),
            new Vector2(-975.6465f, -198.4608f), new Vector2(-978.4541f, -202.2637f), new Vector2(-979.9099f, -203.7871f),
            new Vector2(-981.5075f, -204.3542f), new Vector2(-983.1618f, -204.1651f), new Vector2(-988.5218f, -202.7974f),
            new Vector2(-1004.3939f, -195.3919f), new Vector2(-1007.9106f, -195.3140f), new Vector2(-1010.8883f, -195.5809f),
            new Vector2(-1016.2106f, -200.3734f), new Vector2(-1026.4768f, -211.7375f), new Vector2(-1031.2035f, -220.9445f),
            new Vector2(-1038.2178f, -235.4443f),
        };
        // END surveyed rings

        internal static readonly Rect Bounds = Extents(Outer);
        private static readonly Rect IslandBounds = Extents(Island);
        internal const float InfluenceMargin = 24f;

        internal static bool WithinInfluence(Vector2 xz, float margin = InfluenceMargin) =>
            xz.x >= Bounds.xMin - margin && xz.x <= Bounds.xMax + margin &&
            xz.y >= Bounds.yMin - margin && xz.y <= Bounds.yMax + margin;

        private static Rect Extents(Vector2[] ring)
        {
            Vector2 lo = ring[0], hi = ring[0];
            foreach (var point in ring)
            {
                lo = Vector2.Min(lo, point);
                hi = Vector2.Max(hi, point);
            }
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        internal static bool Contains(Vector2 xz) => Bounds.Contains(xz)
            && CampusSitePlan.Contains(Outer, xz)
            && !(IslandBounds.Contains(xz) && CampusSitePlan.Contains(Island, xz));

        // Exact distance to the closer shore, including the island. Negative in water.
        internal static float SignedDistance(Vector2 xz)
        {
            float nearest = float.PositiveInfinity;
            bool wet = false;
            Accumulate(Outer, xz, ref nearest, ref wet);
            if (wet)
            {
                float dx = Mathf.Max(0f, Mathf.Max(IslandBounds.xMin - xz.x, xz.x - IslandBounds.xMax));
                float dz = Mathf.Max(0f, Mathf.Max(IslandBounds.yMin - xz.y, xz.y - IslandBounds.yMax));
                if (dx * dx + dz * dz <= nearest)
                    Accumulate(Island, xz, ref nearest, ref wet);
            }
            return (wet ? -1f : 1f) * Mathf.Sqrt(nearest);
        }

        private static void Accumulate(Vector2[] ring, Vector2 p, ref float nearest, ref bool wet)
        {
            var a = ring[ring.Length - 1];
            foreach (Vector2 b in ring)
            {
                Vector2 v = b - a;
                Vector2 d = p - a;
                if ((a.y > p.y) != (b.y > p.y) && d.x < v.x * d.y / v.y) wet = !wet;
                // All edges are nonzero. Skip the projection when the edge box is already farther.
                float dx = Mathf.Max(0f, Mathf.Abs(d.x + d.x - v.x) - Mathf.Abs(v.x));
                float dz = Mathf.Max(0f, Mathf.Abs(d.y + d.y - v.y) - Mathf.Abs(v.y));
                if (dx * dx + dz * dz < 4f * nearest)
                {
                    float t = Mathf.Clamp01(Vector2.Dot(d, v) / v.sqrMagnitude);
                    nearest = Mathf.Min(nearest, (d - v * t).sqrMagnitude);
                }
                a = b;
            }
        }

        internal static void Build(Transform root, CampusMaterials m)
        {
            if (!root || m == null || root.Find(Group)) return;
            var water = Resources.Load<GameObject>(Folder + "JadeWater");
            var park = Resources.Load<GameObject>(Folder + "JadePark");
            if (!water || !park) Debug.LogWarning("Check Resources/Rebuild/JadeLake/JadeWater and JadePark.");
            if (!water && !park) return;
            var parent = CampusGeometry.Child(root, Group).transform;
            Material jadeWater = m.Water;
            if (jadeWater && jadeWater.HasProperty("_LakeReflectionAmount"))
            {
                // The real-time reflection camera is scoped to Liren Lake. A private
                // material keeps Jade Lake from sampling that camera with the wrong matrix.
                jadeWater = new Material(jadeWater) { name = "Jade Lake · calm water" };
                jadeWater.SetFloat("_LakeReflectionAmount", 0f);
                if (jadeWater.HasProperty("_LakeReflectionTexture")) jadeWater.SetTexture("_LakeReflectionTexture", null);
            }
            if (water)
            {
                // The FBX is level at local Y=0. Preserve the imported axis basis.
                var lake = Object.Instantiate(water, parent, false);
                lake.name = "翡翠湖 · 古梗水库";
                lake.transform.localPosition = Vector3.up * CampusLayout.WaterHeight;
                lake.layer = 4;
                foreach (var renderer in lake.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.gameObject.layer = 4;
                    renderer.sharedMaterial = jadeWater;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            if (park) DressPark(Object.Instantiate(park, parent, false), m);
        }

        private static void DressPark(GameObject park, CampusMaterials m)
        {
            park.name = "翡翠湖 · 公园与通岛步桥";
            foreach (var renderer in park.GetComponentsInChildren<MeshRenderer>(true))
            {
                // One material per renderer. Tree batches share CampusFoliageLit via the importer.
                string name = renderer.name;
                if (name.EndsWith("_Near"))
                {
                    var pivot = renderer.transform.parent;
                    var distant = pivot.Find(name.Substring(0, name.Length - 5) + "_Far");
                    if (distant && distant.TryGetComponent<MeshRenderer>(out var far))
                    {
                        far.shadowCastingMode = ShadowCastingMode.Off;
                        var lod = pivot.gameObject.AddComponent<LODGroup>();
                        lod.SetLODs(new[] {
                            new LOD(.050f, new Renderer[] { renderer }),
                            new LOD(.006f, new Renderer[] { far })
                        });
                        lod.RecalculateBounds();
                        // A constant reference size gives the same transition distance to narrow tiles.
                        lod.size = 10f;
                    }
                    continue;
                }
                if (name.EndsWith("_Far")) continue;
                renderer.sharedMaterial = name switch
                {
                    "Promenade" => m.Path,
                    "Kerbs" => m.Curbs,
                    "Deck" => m.Wood,
                    "Rails" => m.WoodDark,
                    "Piers" => m.Limestone,
                    "Fittings" => m.DarkTrim,
                    "Stone" => m.Shore,
                    _ => renderer.sharedMaterial
                };
                if (name == "Promenade" || name == "Kerbs") renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (name == "Promenade" || name == "Deck") AddWalkableCollider(renderer.gameObject);
            }
        }

        private static void AddWalkableCollider(GameObject surface)
        {
            if (!surface || surface.GetComponent<MeshCollider>() ||
                !surface.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
            var collider = surface.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            collider.convex = false;
        }
    }
}
