using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
namespace RiseOn.Leaderboard {
    [Serializable] internal sealed class ScoreField {
        [SerializeField] internal string symbol = "Score";
        [SerializeField] internal string unit = "points";
        [SerializeField] internal long min;
        [SerializeField] internal long max = long.MaxValue;
        [SerializeField] internal ScoreDirection direction;
    }
    [Serializable] internal sealed class BoardDefinition {
        [SerializeField] internal string guid = Guid.NewGuid().ToString("N");
        [SerializeField] internal string symbol = "Board";
        [SerializeField] internal string scoreType = "BoardScore";
        [SerializeField] internal ScoreDirection direction;
        [SerializeField] internal List<ScoreField> fields = new() { new ScoreField() };
        [SerializeField] internal string androidId;
        [SerializeField] internal string androidSourceGuid;
        [SerializeField] internal string androidSourceSymbol;
        [SerializeField] internal string iosId;
        [SerializeField] internal IOSBoardType iosType;
        [SerializeField, HideInInspector] internal string resolvedAndroidId;
        [SerializeField, HideInInspector] internal string appliedSymbol, appliedDefinition;
        internal string AndroidId => string.IsNullOrEmpty(androidSourceGuid) ? androidId : resolvedAndroidId;
        internal string DefinitionVersion {
            get {
                var text = new StringBuilder("1|").Append((int)direction).Append('|').Append(scoreType?.Length ?? 0).Append(':').Append(scoreType).Append('|').Append(fields.Count);
                foreach (var field in fields) text.Append('|').Append(field.symbol?.Length ?? 0).Append(':').Append(field.symbol).Append('|').Append(field.unit?.Length ?? 0).Append(':').Append(field.unit).Append('|').Append(field.min.ToString(CultureInfo.InvariantCulture)).Append('|').Append(field.max.ToString(CultureInfo.InvariantCulture)).Append('|').Append((int)field.direction);
                return Hash(text.ToString());
            }
        }
        internal static string Hash(string value) { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant(); }
        internal void Validate() {
            if (!Guid.TryParseExact(guid, "N", out _)) throw new ArgumentException("Board GUID is invalid.");
            if (fields == null || fields.Count is < 1 or > 2) throw new ArgumentException("A board needs one or two fields.");
            if (!Enum.IsDefined(typeof(ScoreDirection), direction) || !Enum.IsDefined(typeof(IOSBoardType), iosType)) throw new ArgumentException("Board direction/type is invalid.");
            BigInteger combinations = 1;
            foreach (var field in fields) {
                if (field.min > field.max || !Enum.IsDefined(typeof(ScoreDirection), field.direction)) throw new ArgumentException("Score bounds/direction are invalid.");
                combinations *= (BigInteger)field.max - field.min + 1;
            }
            if (combinations - 1 > long.MaxValue) throw new ArgumentException("The complete score domain exceeds Int64.");
        }
        internal long Encode(long[] values) {
            Validate(); if (values == null || values.Length != fields.Count) throw new ArgumentException("Score fields do not match this board.");
            long raw = 0;
            for (var i = 0; i < fields.Count; i++) {
                var field = fields[i]; var value = values[i];
                if (value < field.min || value > field.max) throw new ArgumentOutOfRangeException(field.symbol);
                var digit = checked(field.direction == direction ? value - field.min : field.max - value);
                raw = i is 0 ? digit : checked((long)((BigInteger)raw * ((BigInteger)field.max - field.min + 1) + digit));
            }
            return raw;
        }
        internal long[] Decode(long raw) {
            Validate(); if (raw < 0) throw new ArgumentOutOfRangeException(nameof(raw));
            var values = new long[fields.Count]; var remaining = raw;
            for (var i = fields.Count - 1; i >= 0; i--) {
                var field = fields[i]; var width = (BigInteger)field.max - field.min + 1;
                var digit = i is 0 ? remaining : (long)(remaining % width);
                remaining = i is 0 ? 0 : (long)(remaining / width);
                if ((BigInteger)digit >= width) throw new ArgumentOutOfRangeException(nameof(raw));
                values[i] = checked(field.direction == direction ? field.min + digit : field.max - digit);
            }
            return values;
        }
    }
}