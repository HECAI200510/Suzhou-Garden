using System.Collections.Generic;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

public static class AddressablesUtility
{
	public static string GetAddressFromAssetReference(AssetReference reference)
	{
		AsyncOperationHandle<IList<IResourceLocation>> asyncOperationHandle = Addressables.LoadResourceLocationsAsync(reference);
		IList<IResourceLocation> list = asyncOperationHandle.WaitForCompletion();
		if (list.Count > 0)
		{
			string primaryKey = list[0].PrimaryKey;
			asyncOperationHandle.Release();
			return primaryKey;
		}
		asyncOperationHandle.Release();
		return string.Empty;
	}
}
