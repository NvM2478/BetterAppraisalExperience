// netstandard2.1 不包含 C# 9 的 init 所需类型；补一个标准 shim。
// 与游戏内其它 Mod 的兼容层做法一致。
namespace System.Runtime.CompilerServices;

internal static class IsExternalInit
{
}
