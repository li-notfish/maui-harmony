using System;
using Microsoft.Maui.Platform;
using Xunit;

namespace Microsoft.Maui.UnitTests.Platform.HarmonyOS
{
	public class NavigationStackDiffTests
	{
		[Fact]
		public void PopReleasesOnlyRemovedTopPage()
		{
			var root = new object();
			var pushed = new object();

			var removed = NavigationStackDiff.GetPagesToRelease(
				new[] { root, pushed },
				new[] { root });

			Assert.Equal(new[] { pushed }, removed);
		}

		[Fact]
		public void MiddleRemovalReleasesActualPageInsteadOfTail()
		{
			var root = new object();
			var middle = new object();
			var top = new object();

			var removed = NavigationStackDiff.GetPagesToRelease(
				new[] { root, middle, top },
				new[] { root, top });

			Assert.Equal(new[] { middle }, removed);
		}

		[Fact]
		public void ReorderingSamePagesReleasesNothing()
		{
			var first = new object();
			var second = new object();

			var removed = NavigationStackDiff.GetPagesToRelease(
				new[] { first, second },
				new[] { second, first });

			Assert.Empty(removed);
		}

		[Fact]
		public void ResetReleasesAllOldPages()
		{
			var first = new object();
			var second = new object();

			var removed = NavigationStackDiff.GetPagesToRelease(
				new[] { first, second },
				Array.Empty<object>());

			Assert.Equal(new[] { first, second }, removed);
		}

		[Fact]
		public void ComparisonUsesReferencesRatherThanEqualityOverrides()
		{
			var original = new EqualValue();
			var equalButDifferentInstance = new EqualValue();

			var removed = NavigationStackDiff.GetPagesToRelease(
				new[] { original },
				new[] { equalButDifferentInstance });

			Assert.Equal(new[] { original }, removed);
		}

		sealed class EqualValue
		{
			public override bool Equals(object obj) => obj is EqualValue;
			public override int GetHashCode() => 0;
		}
	}
}
