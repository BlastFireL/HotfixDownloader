using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace StarRailHotfix;

internal sealed class HotfixClient
{
	internal const string DefaultVersion = "CNBETAWin4.6.51";

	internal const string DefaultDispatch = "https://globaldp-beta-cn01.bhsr.com/query_dispatch";

	private readonly Action<string> log;

	private readonly HttpClient http;

	private readonly Func<string, string>? translate;

	private static readonly HttpClient SharedHttp = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(30L)
	};

	public HotfixClient(Action<string> log, HttpClient? http = null, Func<string, string>? translate = null)
	{
		this.log = log;
		this.http = http ?? SharedHttp;
		this.translate = translate;
	}

	internal static Uri ValidateUrl(string url, Func<string, string>? translate = null)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? result) || result.Scheme != "https" || result.UserInfo.Length != 0 || result.Fragment.Length != 0)
		{
			throw new InvalidDataException(Translate(translate, "接口地址必须是无凭据、无片段的 HTTPS URL。"));
		}
		return result;
	}

	internal static string BuildUrl(string endpoint, params (string Key, string Value)[] values)
		=> BuildUrl(endpoint, (Func<string, string>?)null, values);

	private static string BuildUrl(string endpoint, Func<string, string>? translate, params (string Key, string Value)[] values)
	{
		Uri uri = ValidateUrl(endpoint, translate);
		return uri.AbsoluteUri + ((uri.Query.Length == 0) ? "?" : "&") + string.Join("&", values.Select(((string Key, string Value) v) => Uri.EscapeDataString(v.Key) + "=" + Uri.EscapeDataString(v.Value)));
	}

	private async Task<byte[]> Request(string url, CancellationToken token)
	{
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(TimeSpan.FromSeconds(30L));
		log("请求：" + url);
		using HttpResponseMessage response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
		response.EnsureSuccessStatusCode();
		if (response.Content.Headers.ContentLength > 4194304)
		{
			throw new InvalidDataException(Translate(translate, "服务器响应过大。"));
		}
		using Stream stream = await response.Content.ReadAsStreamAsync(timeout.Token);
		using MemoryStream output = new MemoryStream();
		byte[] buffer = new byte[8192];
		int num;
		while ((num = await stream.ReadAsync(buffer, timeout.Token)) > 0)
		{
			if (output.Length + num > 4194304)
			{
				throw new InvalidDataException(Translate(translate, "服务器响应过大。"));
			}
			output.Write(buffer, 0, num);
		}
		try
		{
			return Convert.FromBase64String(Encoding.UTF8.GetString(output.ToArray()).Trim());
		}
		catch (FormatException innerException)
		{
			throw new InvalidDataException(Translate(translate, "服务器响应不是有效 Base64 protobuf。"), innerException);
		}
	}

	public async Task<IReadOnlyList<RegionInfo>> QueryRegionsAsync(string dispatch, string version, CancellationToken token)
	{
		if (string.IsNullOrWhiteSpace(version))
		{
			throw new ArgumentException(Translate(translate, "版本不能为空。"));
		}
		List<Proto.Field> list = Proto.Read(await Request(BuildUrl(dispatch, translate, ("version", version), ("language_type", "3"), ("platform_type", "3"), ("channel_id", "1"), ("sub_channel_id", "1"), ("is_new_format", "1")), token));
		CheckCode(list, translate);
		List<RegionInfo> list2 = new List<RegionInfo>();
		foreach (Proto.Field item in list.Where((Proto.Field f) => f.Number == 4 && f.Bytes != null))
		{
			List<Proto.Field> fields = Proto.Read(item.Bytes!);
			string text = Text(fields, 3);
			ValidateUrl(text, translate);
			string text2 = Text(fields, 1);
			string text3 = Text(fields, 2);
			string text4 = Text(fields, 5);
			if (string.IsNullOrWhiteSpace(text4))
			{
				text4 = ((!string.IsNullOrWhiteSpace(text3)) ? text3 : text2);
			}
			list2.Add(new RegionInfo(text2, text3, text, text4));
		}
		if (list2.Count == 0)
		{
			throw new InvalidDataException(Translate(translate, "Dispatch 未返回可用服务器。"));
		}
		log(Translate(translate, $"找到 {list2.Count} 个服务器。"));
		return list2;
	}

	public async Task<HotfixConfig> FetchAsync(RegionInfo region, string version, string seed, CancellationToken token)
	{
		if (string.IsNullOrWhiteSpace(version) || seed.Length == 0 || !seed.All(Uri.IsHexDigit))
		{
			throw new ArgumentException(Translate(translate, "版本不能为空，Seed 必须为十六进制。"));
		}
		List<Proto.Field> fields = Proto.Read(await Request(BuildUrl(region.DispatchUrl, translate, ("version", version), ("platform_type", "1"), ("language_type", "3"), ("dispatch_seed", seed), ("channel_id", "1"), ("sub_channel_id", "1"), ("is_need_url", "1")), token));
		HotfixConfig result = new HotfixConfig(Find("/asb/"), Find("/design_data/"), Find("/lua/"), Find("/ifix/"));
		log(Translate(translate, "Hotfix 地址获取成功；customMdkResVersion 和 customIfixVersion 与原程序一致固定为 0。"));
		return result;
		string Find(string marker)
		{
			string text = "";
			foreach (Proto.Field item in fields.Where((Proto.Field f) => f.Bytes != null))
			{
				string text2;
				try
				{
					text2 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(item.Bytes!);
				}
				catch (DecoderFallbackException)
				{
					continue;
				}
				if (text2.Contains(marker, StringComparison.Ordinal))
				{
					ValidateUrl(text2, translate);
					text = text2;
				}
			}
			if (text.Length == 0)
			{
				throw new InvalidDataException(Translate(translate, $"Gateway 缺少 {marker} 地址。"));
			}
			return text;
		}
	}

	private static string Text(List<Proto.Field> fields, int number)
	{
		return Encoding.UTF8.GetString(fields.LastOrDefault((Proto.Field f) => f.Number == number && f.Bytes != null)?.Bytes ?? Array.Empty<byte>());
	}

	private static void CheckCode(List<Proto.Field> fields, Func<string, string>? translate = null)
	{
		Proto.Field? field = fields.LastOrDefault((Proto.Field f) => f.Number == 1 && f.Wire == 0);
		if (field != null && field.Value != 0L)
		{
			throw new InvalidDataException(Translate(translate, $"Dispatch 错误 {field.Value}：{Text(fields, 2)}"));
		}
	}

	private static string Translate(Func<string, string>? translate, string message) => translate?.Invoke(message) ?? message;
}
