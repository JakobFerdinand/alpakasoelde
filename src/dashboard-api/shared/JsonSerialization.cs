using System.Text.Json;

namespace DashboardApi.Shared;

/// <summary>
/// Die eine JSON-Richtlinie aller Antworten: die Worker-SerializerOptions in <see cref="Program"/>
/// verwenden genau diese Optionen, damit jede Funktion camelCase schreibt. Die Schreibweise des
/// Assistenten-Tabellenschemas entsteht dagegen aus den Spaltenlisten in AssistantTables und bleibt
/// von dieser Einstellung unberührt.
/// </summary>
public static class JsonSerialization
{
	public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
