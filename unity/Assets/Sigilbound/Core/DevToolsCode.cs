#if !SB_STORE
// Written by tools/dev-code/make-code.mjs: don't edit by hand. A salt and a slow, one-way hash of the code that unlocks
// Developer tools (Core/DevTools.cs). The code itself is only on the owner's computer.
namespace Sigilbound.Core
{
    public static class DevToolsCode
    {
        public const int Iterations = 200000;
        public const string Salt = "36biKhTPsyDCO+OgR2SoxQ==";
        public const string Check = "Gs8yWr/IJlJWJgjaK/Il2bAtfteZYLMWM+HvGwbkGbQ=";
    }
}
#endif
