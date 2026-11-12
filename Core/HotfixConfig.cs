using System.Text.Json;

namespace StarRailHotfix;

internal record HotfixConfig(string assetBundleUrl, string exResourceUrl, string luaUrl, string ifixUrl)
{
	public string ToJson()
	{
		return JsonSerializer.Serialize(new
		{
			assetBundleUrl = assetBundleUrl,
			exResourceUrl = exResourceUrl,
			luaUrl = luaUrl,
			ifixUrl = ifixUrl,
			customMdkResVersion = 0,
			customIfixVersion = 0
		}, new JsonSerializerOptions
		{
			WriteIndented = true
		});
	}
}
