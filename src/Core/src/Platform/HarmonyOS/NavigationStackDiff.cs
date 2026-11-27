using System.Collections.Generic;

namespace Microsoft.Maui.Platform
{
	/// <summary>
	/// Computes navigation stack changes without depending on native navigation objects.
	/// </summary>
	internal static class NavigationStackDiff
	{
		internal static IReadOnlyList<T> GetPagesToRelease<T>(IEnumerable<T> oldStack, IReadOnlyList<T> newStack)
			where T : class
		{
			var retainedPages = new HashSet<T>(ReferenceEqualityComparer.Instance);
			for (var i = 0; i < newStack.Count; i++)
				retainedPages.Add(newStack[i]);

			var pagesToRelease = new List<T>();
			foreach (var page in oldStack)
			{
				if (!retainedPages.Contains(page))
					pagesToRelease.Add(page);
			}

			return pagesToRelease;
		}
	}
}
