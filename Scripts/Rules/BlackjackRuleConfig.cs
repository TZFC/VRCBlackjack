/*
Copyright 2022 CentauriCore

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.
 */

namespace CentauriCore.Blackjack
{
    /// <summary>
    /// Rule indices, constants, sanitization, serialization, built-in Classic & Vegas presets,
    /// and custom named preset store helpers. Pure UdonSharp-compatible static class.
    /// </summary>
    public static class BlackjackRuleConfig
    {
        public const int RULE_DEALER_HITS_SOFT_17 = 0;       // 0=S17 (Stand), 1=H17 (Hit)
        public const int RULE_ALLOW_RESPLIT_ACES = 1;        // 0=No, 1=Yes
        public const int RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES = 2; // 0=No, 1=Yes
        public const int RULE_ALLOW_HIT_AFTER_SPLIT_ACES = 3; // 0=No, 1=Yes
        public const int RULE_SURRENDER = 4;                 // 0=None, 1=Late, 2=Early
        public const int RULE_BLACKJACK_PAYOUT = 5;          // 0=3:2, 1=2:1 (always >= 3:2)
        public const int RULE_SUITED_BJ_PAYS_2_TO_1 = 6;     // 0=No, 1=Yes (suited BJ pays 2:1)
        public const int RULE_ALLOW_DOUBLE_AFTER_SPLIT = 7;  // 0=No, 1=Yes (non-Ace splits)
        public const int RULE_DOUBLE_RESTRICTION = 8;        // 0=Any 2, 1=9/10/11, 2=10/11, 3=Any # cards
        public const int RULE_MAX_SPLIT_HANDS = 9;           // 2..4
        public const int RULE_SPLIT_EXACT_RANK_ONLY = 10;    // 0=Any same value (K+Q), 1=Exact rank only
        public const int RULE_DEALER_PEEK = 11;              // 0=American Peek, 1=ENHC, 2=ENHC OBO
        public const int RULE_ALLOW_INSURANCE = 12;          // 0=No, 1=Yes
        public const int RULE_FIVE_CARD_CHARLIE = 13;        // 0=No, 1=Yes
        public const int RULE_SPLIT_21_IS_BLACKJACK = 14;    // 0=No, 1=Yes
        public const int RULE_ALLOW_SURRENDER_AFTER_SPLIT = 15; // 0=No, 1=Yes
        public const int RULE_ALLOW_SURRENDER_VS_ACE = 16;   // 0=No, 1=Yes
        public const int RULE_DECK_COUNT = 17;               // 1..8
        public const int RULE_PENETRATION_PERCENT = 18;      // 50..90
        public const int RULE_THINKING_TIMEOUT = 19;         // 0=Off, or 10/15/20/30/45/60/90/120s

        public const int RULE_COUNT = 20;

        public const int SURRENDER_NONE = 0;
        public const int SURRENDER_LATE = 1;
        public const int SURRENDER_EARLY = 2;

        public const int BJ_PAYOUT_3_TO_2 = 0;
        public const int BJ_PAYOUT_2_TO_1 = 1;

        public const int DOUBLE_ANY_TWO = 0;
        public const int DOUBLE_9_10_11 = 1;
        public const int DOUBLE_10_11 = 2;
        public const int DOUBLE_ANY_CARDS = 3;

        public const int PEEK_AMERICAN = 0;
        public const int PEEK_ENHC = 1;
        public const int PEEK_ENHC_OBO = 2;

        public const string PRESET_CLASSIC_NAME = "Classic";
        public const string PRESET_VEGAS_NAME = "Vegas";
        public const int MAX_CUSTOM_PRESETS = 32;
        public const int MAX_PRESET_NAME_LENGTH = 24;

        // Default blocking-phase timeouts and owner-heartbeat thresholds (seconds)
        public const float DEFAULT_CUT_DECK_TIMEOUT_SECONDS = 20f;
        public const float DEFAULT_EARLY_SURRENDER_TIMEOUT_SECONDS = 15f;
        public const float DEFAULT_INSURANCE_TIMEOUT_SECONDS = 15f;
        public const float DEFAULT_PLAYER_TURN_TIMEOUT_SECONDS = 30f;
        public const float DEFAULT_OWNER_HEARTBEAT_INTERVAL_SECONDS = 2f;
        public const float DEFAULT_OWNER_HEARTBEAT_STALE_SECONDS = 12f;

        /// <summary>
        /// Classic preset: Stay S17, allow all actions after splitting Aces (RSA, DASA, HASA),
        /// Late Surrender, 3:2 Blackjack, DAS, Double Any 2, Max 4 hands, American Peek, 6 decks, 75% pen.
        /// </summary>
        public static int[] CreateClassicRules()
        {
            int[] rules = new int[RULE_COUNT];
            rules[RULE_DEALER_HITS_SOFT_17] = 0;
            rules[RULE_ALLOW_RESPLIT_ACES] = 1;
            rules[RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] = 1;
            rules[RULE_ALLOW_HIT_AFTER_SPLIT_ACES] = 1;
            rules[RULE_SURRENDER] = SURRENDER_LATE;
            rules[RULE_BLACKJACK_PAYOUT] = BJ_PAYOUT_3_TO_2;
            rules[RULE_SUITED_BJ_PAYS_2_TO_1] = 0;
            rules[RULE_ALLOW_DOUBLE_AFTER_SPLIT] = 1;
            rules[RULE_DOUBLE_RESTRICTION] = DOUBLE_ANY_TWO;
            rules[RULE_MAX_SPLIT_HANDS] = 4;
            rules[RULE_SPLIT_EXACT_RANK_ONLY] = 0;
            rules[RULE_DEALER_PEEK] = PEEK_AMERICAN;
            rules[RULE_ALLOW_INSURANCE] = 1;
            rules[RULE_FIVE_CARD_CHARLIE] = 0;
            rules[RULE_SPLIT_21_IS_BLACKJACK] = 0;
            rules[RULE_ALLOW_SURRENDER_AFTER_SPLIT] = 0;
            rules[RULE_ALLOW_SURRENDER_VS_ACE] = 1;
            rules[RULE_DECK_COUNT] = 6;
            rules[RULE_PENETRATION_PERCENT] = 75;
            rules[RULE_THINKING_TIMEOUT] = (int)DEFAULT_PLAYER_TURN_TIMEOUT_SECONDS;
            return rules;
        }

        /// <summary>
        /// Vegas preset: Hit S17 (H17), disallow any action after splitting Aces (no RSA, no DASA, no HASA),
        /// Late Surrender, 3:2 Blackjack, DAS, Double Any 2, Max 4 hands, American Peek, 6 decks, 75% pen.
        /// </summary>
        public static int[] CreateVegasRules()
        {
            int[] rules = CreateClassicRules();
            rules[RULE_DEALER_HITS_SOFT_17] = 1;
            rules[RULE_ALLOW_RESPLIT_ACES] = 0;
            rules[RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] = 0;
            rules[RULE_ALLOW_HIT_AFTER_SPLIT_ACES] = 0;
            return rules;
        }

        public static int[] CloneRules(int[] src)
        {
            if (src == null) return CreateClassicRules();
            int[] copy = new int[RULE_COUNT];
            int limit = src.Length < RULE_COUNT ? src.Length : RULE_COUNT;
            for (int i = 0; i < limit; i++)
            {
                copy[i] = src[i];
            }
            if (src.Length < RULE_COUNT)
            {
                int[] defaults = CreateClassicRules();
                for (int i = src.Length; i < RULE_COUNT; i++)
                {
                    copy[i] = defaults[i];
                }
            }
            return SanitizeRules(copy);
        }

        public static bool RulesEqual(int[] a, int[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length < RULE_COUNT || b.Length < RULE_COUNT) return false;
            for (int i = 0; i < RULE_COUNT; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        /// <summary>
        /// Clamps every rule value to its valid domain (and enforces BJ payout >= 3:2).
        /// </summary>
        public static int[] SanitizeRules(int[] rules)
        {
            if (rules == null || rules.Length < RULE_COUNT)
            {
                rules = CloneRules(rules);
            }

            rules[RULE_DEALER_HITS_SOFT_17] = rules[RULE_DEALER_HITS_SOFT_17] != 0 ? 1 : 0;
            rules[RULE_ALLOW_RESPLIT_ACES] = rules[RULE_ALLOW_RESPLIT_ACES] != 0 ? 1 : 0;
            rules[RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] = rules[RULE_ALLOW_DOUBLE_AFTER_SPLIT_ACES] != 0 ? 1 : 0;
            rules[RULE_ALLOW_HIT_AFTER_SPLIT_ACES] = rules[RULE_ALLOW_HIT_AFTER_SPLIT_ACES] != 0 ? 1 : 0;

            int surr = rules[RULE_SURRENDER];
            if (surr < SURRENDER_NONE) surr = SURRENDER_NONE;
            if (surr > SURRENDER_EARLY) surr = SURRENDER_EARLY;
            rules[RULE_SURRENDER] = surr;

            // Blackjack always pays 3:2 or more (0 = 3:2, 1 = 2:1)
            int pay = rules[RULE_BLACKJACK_PAYOUT];
            if (pay < BJ_PAYOUT_3_TO_2) pay = BJ_PAYOUT_3_TO_2;
            if (pay > BJ_PAYOUT_2_TO_1) pay = BJ_PAYOUT_2_TO_1;
            rules[RULE_BLACKJACK_PAYOUT] = pay;

            rules[RULE_SUITED_BJ_PAYS_2_TO_1] = rules[RULE_SUITED_BJ_PAYS_2_TO_1] != 0 ? 1 : 0;
            rules[RULE_ALLOW_DOUBLE_AFTER_SPLIT] = rules[RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0 ? 1 : 0;

            int dbl = rules[RULE_DOUBLE_RESTRICTION];
            if (dbl < DOUBLE_ANY_TWO) dbl = DOUBLE_ANY_TWO;
            if (dbl > DOUBLE_ANY_CARDS) dbl = DOUBLE_ANY_CARDS;
            rules[RULE_DOUBLE_RESTRICTION] = dbl;

            int maxSplit = rules[RULE_MAX_SPLIT_HANDS];
            if (maxSplit < 2) maxSplit = 2;
            if (maxSplit > 4) maxSplit = 4;
            rules[RULE_MAX_SPLIT_HANDS] = maxSplit;

            rules[RULE_SPLIT_EXACT_RANK_ONLY] = rules[RULE_SPLIT_EXACT_RANK_ONLY] != 0 ? 1 : 0;

            int peek = rules[RULE_DEALER_PEEK];
            if (peek < PEEK_AMERICAN) peek = PEEK_AMERICAN;
            if (peek > PEEK_ENHC_OBO) peek = PEEK_ENHC_OBO;
            rules[RULE_DEALER_PEEK] = peek;

            rules[RULE_ALLOW_INSURANCE] = rules[RULE_ALLOW_INSURANCE] != 0 ? 1 : 0;
            rules[RULE_FIVE_CARD_CHARLIE] = rules[RULE_FIVE_CARD_CHARLIE] != 0 ? 1 : 0;
            rules[RULE_SPLIT_21_IS_BLACKJACK] = rules[RULE_SPLIT_21_IS_BLACKJACK] != 0 ? 1 : 0;
            rules[RULE_ALLOW_SURRENDER_AFTER_SPLIT] = rules[RULE_ALLOW_SURRENDER_AFTER_SPLIT] != 0 ? 1 : 0;
            rules[RULE_ALLOW_SURRENDER_VS_ACE] = rules[RULE_ALLOW_SURRENDER_VS_ACE] != 0 ? 1 : 0;

            int decks = rules[RULE_DECK_COUNT];
            if (decks < 1) decks = 1;
            if (decks > 8) decks = 8;
            rules[RULE_DECK_COUNT] = decks;

            int pen = rules[RULE_PENETRATION_PERCENT];
            if (pen < 50) pen = 50;
            if (pen > 90) pen = 90;
            rules[RULE_PENETRATION_PERCENT] = pen;

            rules[RULE_THINKING_TIMEOUT] = SanitizeThinkingTimeout(rules[RULE_THINKING_TIMEOUT]);

            return rules;
        }

        public static int[] GetThinkingTimeoutSteps()
        {
            return new int[] { 0, 10, 15, 20, 30, 45, 60, 90, 120 };
        }

        public static int SanitizeThinkingTimeout(int seconds)
        {
            if (seconds <= 0) return 0;
            int[] steps = GetThinkingTimeoutSteps();
            int best = steps[1];
            int bestDiff = seconds > best ? seconds - best : best - seconds;
            for (int i = 2; i < steps.Length; i++)
            {
                int d = seconds > steps[i] ? seconds - steps[i] : steps[i] - seconds;
                if (d < bestDiff)
                {
                    bestDiff = d;
                    best = steps[i];
                }
            }
            return best;
        }

        public static int NextThinkingTimeout(int current)
        {
            int clean = SanitizeThinkingTimeout(current);
            int[] steps = GetThinkingTimeoutSteps();
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] == clean)
                {
                    return steps[(i + 1) % steps.Length];
                }
            }
            return (int)DEFAULT_PLAYER_TURN_TIMEOUT_SECONDS;
        }

        public static int PrevThinkingTimeout(int current)
        {
            int clean = SanitizeThinkingTimeout(current);
            int[] steps = GetThinkingTimeoutSteps();
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] == clean)
                {
                    return steps[(i - 1 + steps.Length) % steps.Length];
                }
            }
            return (int)DEFAULT_PLAYER_TURN_TIMEOUT_SECONDS;
        }

        public static string SerializeRules(int[] rules)
        {
            int[] clean = CloneRules(rules);
            string s = "v1:";
            for (int i = 0; i < RULE_COUNT; i++)
            {
                if (i > 0) s += ",";
                s += clean[i].ToString();
            }
            return s;
        }

        public static int[] DeserializeRules(string data)
        {
            int[] rules = CreateClassicRules();
            if (string.IsNullOrEmpty(data)) return rules;

            string body = data;
            if (body.StartsWith("v1:"))
            {
                body = body.Substring(3);
            }

            string[] parts = body.Split(',');
            int count = parts.Length < RULE_COUNT ? parts.Length : RULE_COUNT;
            for (int i = 0; i < count; i++)
            {
                int val;
                if (int.TryParse(parts[i], out val))
                {
                    rules[i] = val;
                }
            }

            return SanitizeRules(rules);
        }

        public static string DescribeRulesShort(int[] rules)
        {
            int[] r = CloneRules(rules);
            string s17 = r[RULE_DEALER_HITS_SOFT_17] != 0 ? "H17" : "S17";
            string das = r[RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0 ? "DAS" : "NDAS";
            string rsa = r[RULE_ALLOW_RESPLIT_ACES] != 0 ? "RSA" : "NoRSA";
            string surr = "NoSurr";
            if (r[RULE_SURRENDER] == SURRENDER_LATE) surr = "LS";
            else if (r[RULE_SURRENDER] == SURRENDER_EARLY) surr = "ES";

            string pay = r[RULE_BLACKJACK_PAYOUT] == BJ_PAYOUT_2_TO_1 ? "2:1" : (r[RULE_SUITED_BJ_PAYS_2_TO_1] != 0 ? "3:2(Suited2:1)" : "3:2");
            string peek = r[RULE_DEALER_PEEK] == PEEK_AMERICAN ? "Peek" : (r[RULE_DEALER_PEEK] == PEEK_ENHC ? "ENHC" : "OBO");
            return r[RULE_DECK_COUNT].ToString() + "D " + s17 + " " + das + " " + rsa + " " + surr + " " + pay + " " + peek;
        }

        public static string FormatHalfChips(int halfUnits)
        {
            bool neg = halfUnits < 0;
            int abs = neg ? -halfUnits : halfUnits;
            int whole = abs / 2;
            int rem = abs % 2;
            string prefix = neg ? "-" : "";
            if (rem == 0) return prefix + whole.ToString();
            return prefix + whole.ToString() + ".5";
        }

        // --- Custom Preset Store Helpers ---
        // Format: "name1=v1:0,1,...|name2=v1:0,1,..."

        public static string SanitizePresetName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "";
            string s = rawName.Trim();
            s = s.Replace("|", "");
            s = s.Replace("=", "");
            s = s.Replace("\r", "");
            s = s.Replace("\n", "");
            s = s.Trim();
            if (s.Length > MAX_PRESET_NAME_LENGTH)
            {
                s = s.Substring(0, MAX_PRESET_NAME_LENGTH).Trim();
            }
            return s;
        }

        public static bool IsBuiltInPresetName(string name)
        {
            string clean = SanitizePresetName(name);
            if (string.IsNullOrEmpty(clean)) return false;
            string lower = clean.ToLower();
            return lower == "classic" || lower == "vegas";
        }

        public static int GetCustomPresetCount(string blob)
        {
            if (string.IsNullOrEmpty(blob)) return 0;
            string[] entries = blob.Split('|');
            int count = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                int eq = entries[i].IndexOf('=');
                if (eq > 0)
                {
                    string n = SanitizePresetName(entries[i].Substring(0, eq));
                    if (!string.IsNullOrEmpty(n) && !IsBuiltInPresetName(n))
                    {
                        count++;
                    }
                }
            }
            if (count > MAX_CUSTOM_PRESETS) count = MAX_CUSTOM_PRESETS;
            return count;
        }

        public static string[] ParsePresetStoreNames(string blob)
        {
            int count = GetCustomPresetCount(blob);
            string[] names = new string[count];
            if (count == 0) return names;

            string[] entries = blob.Split('|');
            int idx = 0;
            for (int i = 0; i < entries.Length && idx < count; i++)
            {
                int eq = entries[i].IndexOf('=');
                if (eq > 0)
                {
                    string n = SanitizePresetName(entries[i].Substring(0, eq));
                    if (!string.IsNullOrEmpty(n) && !IsBuiltInPresetName(n))
                    {
                        names[idx] = n;
                        idx++;
                    }
                }
            }
            return names;
        }

        public static string[] ParsePresetStoreRuleStrings(string blob)
        {
            int count = GetCustomPresetCount(blob);
            string[] ruleStrings = new string[count];
            if (count == 0) return ruleStrings;

            string[] entries = blob.Split('|');
            int idx = 0;
            for (int i = 0; i < entries.Length && idx < count; i++)
            {
                int eq = entries[i].IndexOf('=');
                if (eq > 0)
                {
                    string n = SanitizePresetName(entries[i].Substring(0, eq));
                    if (!string.IsNullOrEmpty(n) && !IsBuiltInPresetName(n))
                    {
                        ruleStrings[idx] = entries[i].Substring(eq + 1);
                        idx++;
                    }
                }
            }
            return ruleStrings;
        }

        public static string SerializePresetStore(string[] names, string[] ruleStrings, int count)
        {
            if (names == null || ruleStrings == null || count <= 0) return "";
            int limit = count < names.Length ? count : names.Length;
            if (limit > ruleStrings.Length) limit = ruleStrings.Length;
            if (limit > MAX_CUSTOM_PRESETS) limit = MAX_CUSTOM_PRESETS;

            string blob = "";
            for (int i = 0; i < limit; i++)
            {
                string n = SanitizePresetName(names[i]);
                if (string.IsNullOrEmpty(n) || IsBuiltInPresetName(n)) continue;
                if (blob.Length > 0) blob += "|";
                blob += n + "=" + ruleStrings[i];
            }
            return blob;
        }

        public static string UpsertCustomPreset(string blob, string rawName, int[] rules, out bool ok, out string errorMsg)
        {
            string cleanName = SanitizePresetName(rawName);
            if (string.IsNullOrEmpty(cleanName))
            {
                ok = false;
                errorMsg = "Preset name cannot be empty.";
                return blob != null ? blob : "";
            }
            if (IsBuiltInPresetName(cleanName))
            {
                ok = false;
                errorMsg = "Cannot overwrite built-in Classic or Vegas presets.";
                return blob != null ? blob : "";
            }

            string[] names = ParsePresetStoreNames(blob);
            string[] ruleStrings = ParsePresetStoreRuleStrings(blob);
            string serialized = SerializeRules(rules);

            string lowerTarget = cleanName.ToLower();
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].ToLower() == lowerTarget)
                {
                    names[i] = cleanName;
                    ruleStrings[i] = serialized;
                    ok = true;
                    errorMsg = "";
                    return SerializePresetStore(names, ruleStrings, names.Length);
                }
            }

            if (names.Length >= MAX_CUSTOM_PRESETS)
            {
                ok = false;
                errorMsg = "Maximum number of custom presets reached.";
                return blob != null ? blob : "";
            }

            string[] nextNames = new string[names.Length + 1];
            string[] nextRules = new string[ruleStrings.Length + 1];
            for (int i = 0; i < names.Length; i++)
            {
                nextNames[i] = names[i];
                nextRules[i] = ruleStrings[i];
            }
            nextNames[names.Length] = cleanName;
            nextRules[ruleStrings.Length] = serialized;

            ok = true;
            errorMsg = "";
            return SerializePresetStore(nextNames, nextRules, nextNames.Length);
        }

        public static string DeleteCustomPreset(string blob, string rawName, out bool ok, out string errorMsg)
        {
            string cleanName = SanitizePresetName(rawName);
            if (string.IsNullOrEmpty(cleanName))
            {
                ok = false;
                errorMsg = "Preset name cannot be empty.";
                return blob != null ? blob : "";
            }
            if (IsBuiltInPresetName(cleanName))
            {
                ok = false;
                errorMsg = "Cannot delete built-in Classic or Vegas presets.";
                return blob != null ? blob : "";
            }

            string[] names = ParsePresetStoreNames(blob);
            string[] ruleStrings = ParsePresetStoreRuleStrings(blob);
            string lowerTarget = cleanName.ToLower();
            int foundIdx = -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].ToLower() == lowerTarget)
                {
                    foundIdx = i;
                    break;
                }
            }

            if (foundIdx < 0)
            {
                ok = false;
                errorMsg = "Preset not found.";
                return blob != null ? blob : "";
            }

            string[] nextNames = new string[names.Length - 1];
            string[] nextRules = new string[ruleStrings.Length - 1];
            int dst = 0;
            for (int i = 0; i < names.Length; i++)
            {
                if (i == foundIdx) continue;
                nextNames[dst] = names[i];
                nextRules[dst] = ruleStrings[i];
                dst++;
            }

            ok = true;
            errorMsg = "";
            return SerializePresetStore(nextNames, nextRules, nextNames.Length);
        }

        public static string[] GetAllPresetNames(string blob)
        {
            string[] customNames = ParsePresetStoreNames(blob);
            string[] all = new string[2 + customNames.Length];
            all[0] = PRESET_CLASSIC_NAME;
            all[1] = PRESET_VEGAS_NAME;
            for (int i = 0; i < customNames.Length; i++)
            {
                all[2 + i] = customNames[i];
            }
            return all;
        }

        public static int[] GetPresetRulesByIndex(string blob, int index)
        {
            if (index == 0) return CreateClassicRules();
            if (index == 1) return CreateVegasRules();

            string[] ruleStrings = ParsePresetStoreRuleStrings(blob);
            int customIdx = index - 2;
            if (customIdx >= 0 && customIdx < ruleStrings.Length)
            {
                return DeserializeRules(ruleStrings[customIdx]);
            }

            return CreateClassicRules();
        }
    }
}
