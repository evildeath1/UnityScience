using System.Runtime.CompilerServices;

// 让 Tests / Editor 程序集可访问本 Runtime 的 internal 类型（流场、烘焙器、网格等内部系统）。
[assembly: InternalsVisibleTo("UnityScience.CrowdFlow.Tests")]
[assembly: InternalsVisibleTo("UnityScience.CrowdFlow.Editor")]
