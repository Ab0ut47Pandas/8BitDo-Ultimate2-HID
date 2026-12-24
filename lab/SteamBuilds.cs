// Data for the two offline-tested readers. No Steam DLLs are embedded.
// Each recipe stores only the XOR differences at the PE checksum and axis conversion.
// The same delta reverses the change. Both directions require exact whole-file hashes.
namespace Ultimate2Lab
{
    sealed partial class SteamBuild
    {
        internal static readonly SteamBuild[] Supported = {
            new SteamBuild("11.15.70.27", "ab5541ec5", 3093144, 0x160, 0xde05b,
                "e8656a70d57eb5cfa5e20a4c96c45f7f72325a3a109135e919d033f233fa3fb7",
                "55a6d7993ad945fa26ee30b046d553e3c1d7c7b8f97c064e491158af1aad30df",
                "e2ee0000fcb95737fac70335f6c7033d8602063d82491910f618020605ab491910fe1b02060d1e3c" +
                "f266bd0151cc1eb5b142029657e16f642665a3f00aaa0d8f17d13448277e210408cb4840a6e340a3" +
                "640bb4104a45847b8542023ffc37ffd4be5bf7afd307278a48aa7d443f0a698e74ded75bf7ea8923" +
                "355670512e856fff7b482da5474e94c8660f6ef1d41e450cb1994a8df6662cc0440001cc59bfb64c" +
                "8c208b8ab8e178aa06ff70b647ef0452758433c000158c5e3bec0d2d0b51243ee834658cc0afb200" +
                "39bd422f61e8d01acfc053fc0d283a6923ae8400ec08a9c6bf4a8b2547a70dac42c5cb41866e0f8c" +
                "ce37fceddb8099278317bc70f41506a9cb2323c45c10b840d19fb859f69ffe509fcb5078d12d9290" +
                "639fbc50d49f2758d12093d81b46d81b5d789be29390"),
            new SteamBuild("11.36.18.21", "c53ff74f2", 3099800, 0x168, 0xe01bb,
                "547c92083d65045f7df0415b3ba17e59df9b5a4b550cfc8410b4d1606da7e414",
                "481a4b2e7a77291b35128f4a767629f2482bd231c2879be7454a67315c8a5d6c",
                "1c0a0000fcb957376a2404356624043dc677063dc23c1910f658770605eb3c1910fe5b77060d5e49" +
                "f266bd0151cc1eb5b142029657e16f642665a3f00aaa0d8f17d13448277e210408cb4840a6e3a0c3" +
                "640bb4104a45847b8542023ffc37ffd4be5bf7afa3db278a48aa7d443f0a698e74ded75bf7ea8923" +
                "355670512e856fff7b482da5474e94c8660f6ef1d41e450cd1fa4a8df6662cc0440001cc59bfb64c" +
                "8c208b8ab8e1a87606ff70b647ef0452758433c000158c5e3bec0d2d0b51243ee834658cc0afb200" +
                "39bd422f61e8d01acfc0b39f0d283a6923ae8400ec08a9e6dc4a8b2547a70dac1219cb41866e0f8c" +
                "ce37fceddbd045278317bc70f41506a9cb2323c45c10b840d19fb859f69ffe509fcb5078b14e9290" +
                "639fbc50d49f2758d12093d81b46d81b5d784b3d9390"),
        };
    }
}
