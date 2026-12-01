using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Core.Data
{
    /// <summary>JSON helpers shared by data readers.</summary>
    internal static class DataJson
    {
        /// <summary>
        /// Parses one file. On invalid JSON adds an error and returns false.
        /// Comments are allowed; date-like strings stay strings; line info is kept;
        /// a key repeated within one object is an error (otherwise the last one silently wins).
        /// </summary>
        public static bool TryParse(string json, string source, List<string> errors, out JToken root)
        {
            try
            {
                using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
                {
                    var settings = new JsonLoadSettings
                    {
                        CommentHandling = CommentHandling.Ignore,
                        LineInfoHandling = LineInfoHandling.Load,
                        DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
                    };
                    root = JToken.ReadFrom(reader, settings);
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.Comment)
                            throw new JsonReaderException($"Unexpected content after the root value at line {reader.LineNumber}.");
                    }
                    return true;
                }
            }
            catch (JsonReaderException e)
            {
                errors.Add($"{source}: invalid JSON: {e.Message}");
                root = null;
                return false;
            }
        }

        /// <summary>"source:line" for a token, or just source if it has no line info.</summary>
        public static string At(string source, JToken token)
        {
            return token is IJsonLineInfo info && info.HasLineInfo()
                ? $"{source}:{info.LineNumber}"
                : source;
        }
    }
}