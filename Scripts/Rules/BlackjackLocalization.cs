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
    /// Centralized English / Simplified Chinese localization for all VRCBlackjack UI surfaces.
    /// Pure UdonSharp-compatible static class (no generics, Dictionary, or LINQ).
    /// Defaults to English (LANG_EN = 0).
    /// </summary>
    public static class BlackjackLocalization
    {
        public const int LANG_EN = 0;
        public const int LANG_ZH_CN = 1;

        public const string STATUS_NONE = "";
        public const string STATUS_TAKE_OWNERSHIP = "take_ownership";
        public const string STATUS_FINISH_HAND = "finish_hand";
        public const string STATUS_SHOE_RESHUFFLED = "shoe_reshuffled";
        public const string STATUS_LOADED_CLASSIC = "loaded_classic";
        public const string STATUS_LOADED_VEGAS = "loaded_vegas";
        public const string STATUS_LOADED_PRESET = "loaded_preset";
        public const string STATUS_SAVED_PRESET = "saved_preset";
        public const string STATUS_DELETED_PRESET = "deleted_preset";
        public const string STATUS_CANNOT_DELETE_BUILTIN = "cannot_delete_builtin";
        public const string STATUS_RAW = "raw";

        public static bool IsChinese(int lang)
        {
            return lang == LANG_ZH_CN;
        }

        public static int ToggleLanguage(int currentLang)
        {
            return currentLang == LANG_ZH_CN ? LANG_EN : LANG_ZH_CN;
        }

        public static string GetLanguageToggleButtonText(int currentLang)
        {
            return currentLang == LANG_ZH_CN ? "English" : "简体中文";
        }

        public static string FormatPresetDisplayName(string presetName, int lang)
        {
            if (string.IsNullOrEmpty(presetName)) return "";
            if (!IsChinese(lang)) return presetName;

            if (presetName == BlackjackRuleConfig.PRESET_CLASSIC_NAME) return "经典";
            if (presetName == BlackjackRuleConfig.PRESET_VEGAS_NAME) return "拉斯维加斯";
            if (presetName == "Custom") return "自定义";
            return presetName;
        }

        public static string TranslateStaticText(string englishKey, int lang)
        {
            if (string.IsNullOrEmpty(englishKey)) return "";
            if (!IsChinese(lang)) return englishKey;

            // Dealer & Table UI (Auto Canvas, Manual Canvas, Reset Button, Table Canvas)
            if (englishKey == "Start Game") return "开始游戏";
            if (englishKey == "Take Control of Table") return "接管牌桌";
            if (englishKey == "Deck Count") return "牌副数";
            if (englishKey == "Helpers") return "点数提示";
            if (englishKey == "Swap to Manual Play") return "切换手动发牌";
            if (englishKey == "Swap to AI Play") return "切换自动发牌";
            if (englishKey == "Use Chips") return "启用筹码";
            if (englishKey == "Adjust Dealer Height") return "调整庄家高度";
            if (englishKey == "Reset Chips") return "重置筹码";
            if (englishKey == "Reset Table") return "重置牌桌";
            if (englishKey == "Bust") return "爆牌";

            // Player Seat, Chip Panel, Dealer-Player UI, and Action Buttons
            if (englishKey == "Join Game") return "加入游戏";
            if (englishKey == "LEAVE GAME") return "离开游戏";
            if (englishKey == "NEXT HAND") return "下一局";
            if (englishKey == "Hit Me") return "要牌";
            if (englishKey == "Stand") return "停牌";
            if (englishKey == "Split") return "分牌";
            if (englishKey == "Double") return "加倍";
            if (englishKey == "Surrender") return "投降";
            if (englishKey == "Play Hand") return "继续本局";
            if (englishKey == "Insurance") return "买保险";
            if (englishKey == "Even Money") return "等额赔付";
            if (englishKey == "No Ins") return "不买保险";
            if (englishKey == "Current Bet") return "当前下注";
            if (englishKey == "Total Chips") return "总筹码";
            if (englishKey == "Win") return "获胜";
            if (englishKey == "Lost") return "输了";
            if (englishKey == "Draw") return "平局";
            if (englishKey == "HAS STOOD") return "已停牌";
            if (englishKey == "Top Deck") return "主手牌";
            if (englishKey == "Bottom Deck") return "分牌手";
            if (englishKey == "CUT") return "切牌";

            // Count Indicator Panel
            if (englishKey == "SHOE & COUNT") return "牌靴与算牌";

            // Rules Panel Static Header, Buttons & 19 Rule Titles
            if (englishKey == "BLACKJACK RULES & PRESETS") return "21点规则与预设";
            if (englishKey == "RESHUFFLE SHOE") return "重新洗牌";
            if (englishKey == "CLASSIC") return "经典";
            if (englishKey == "VEGAS") return "拉斯维加斯";
            if (englishKey == "LOAD") return "加载";
            if (englishKey == "DEL") return "删除";
            if (englishKey == "Enter preset name...") return "输入预设名称...";
            if (englishKey == "SAVE PRESET") return "保存预设";

            if (englishKey == "Dealer Soft 17") return "庄家软17点";
            if (englishKey == "Resplit Aces") return "A可再分牌";
            if (englishKey == "Double Split Aces") return "分A后加倍";
            if (englishKey == "Hit Split Aces") return "分A后要牌";
            if (englishKey == "Surrender After Split") return "分牌后投降";
            if (englishKey == "Surrender vs Ace") return "对庄家A投降";
            if (englishKey == "Blackjack Payout") return "黑杰克赔率";
            if (englishKey == "Suited BJ Pays 2:1") return "同花黑杰克2:1";
            if (englishKey == "Double After Split") return "分牌后加倍";
            if (englishKey == "Double Allowed") return "加倍条件";
            if (englishKey == "Max Split Hands") return "最多分牌手数";
            if (englishKey == "Split Match") return "分牌条件";
            if (englishKey == "Dealer Peek") return "庄家看底牌";
            if (englishKey == "Insurance / Even $") return "保险 / 等额赔付";
            if (englishKey == "5-Card Charlie") return "五小龙";
            if (englishKey == "Split 21 is BJ") return "分牌21点算黑杰克";
            if (englishKey == "Penetration") return "切牌深度";

            // Strategy Wall Static Titles, Legends & Table Headers
            if (englishKey == "BASIC STRATEGY & COUNT DEVIATIONS") return "基本策略与算牌偏移";
            if (englishKey == "H = Hit") return "要 = 要牌";
            if (englishKey == "S = Stand") return "停 = 停牌";
            if (englishKey == "D = Double") return "倍 = 加倍";
            if (englishKey == "Y = Split") return "分 = 分牌";
            if (englishKey == "N = Don't Split") return "不 = 不分牌";
            if (englishKey == "SUR = Surrender") return "降 = 投降";
            if (englishKey == "HARD TOTALS") return "硬牌点数";
            if (englishKey == "SOFT TOTALS") return "软牌点数";
            if (englishKey == "PAIR SPLITS") return "对子分牌";
            if (englishKey == "P \\ D") return "闲 \\ 庄";
            if (englishKey == "PAIR \\ D") return "对子 \\ 庄";

            return englishKey;
        }

        // --- Toggle Button Labels ---

        public static string GetRulesToggleText(bool visible, int lang)
        {
            if (IsChinese(lang)) return visible ? "隐藏规则面板" : "显示规则面板";
            return visible ? "HIDE RULES PANEL" : "SHOW RULES PANEL";
        }

        public static string GetStrategyToggleText(bool visible, int lang)
        {
            if (IsChinese(lang)) return visible ? "隐藏策略表" : "显示策略表";
            return visible ? "HIDE STRATEGY CHART" : "SHOW STRATEGY CHART";
        }

        public static string GetCountsToggleText(bool showCounts, int lang)
        {
            if (IsChinese(lang)) return showCounts ? "隐藏算牌" : "显示算牌";
            return showCounts ? "HIDE COUNTS" : "SHOW COUNTS";
        }

        // --- Rules Panel Dynamic Strings ---

        public static string FormatActivePreset(string presetName, int lang)
        {
            string display = FormatPresetDisplayName(presetName, lang);
            return IsChinese(lang) ? ("当前预设: " + display) : ("Active: " + display);
        }

        public static string FormatShoeStatus(int remaining, int total, bool needsCut, bool wasBurned, int lang)
        {
            if (IsChinese(lang))
            {
                string s = "牌靴: " + remaining.ToString() + "/" + total.ToString();
                if (needsCut) s += " (待切牌)";
                else if (wasBurned) s += " (已烧1张)";
                return s;
            }

            string en = "Shoe: " + remaining.ToString() + "/" + total.ToString();
            if (needsCut) en += " (Needs Cut)";
            else if (wasBurned) en += " (Burned 1)";
            return en;
        }

        public static string DescribeRulesShort(int[] rules, int lang)
        {
            if (!IsChinese(lang))
            {
                return BlackjackRuleConfig.DescribeRulesShort(rules);
            }

            int[] r = BlackjackRuleConfig.CloneRules(rules);
            string s17 = r[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0 ? "软17要" : "软17停";
            string das = r[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0 ? "分后加倍" : "分后禁倍";
            string rsa = r[BlackjackRuleConfig.RULE_ALLOW_RESPLIT_ACES] != 0 ? "A可再分" : "A禁再分";
            string surr = "禁投降";
            if (r[BlackjackRuleConfig.RULE_SURRENDER] == BlackjackRuleConfig.SURRENDER_LATE) surr = "延迟投降";
            else if (r[BlackjackRuleConfig.RULE_SURRENDER] == BlackjackRuleConfig.SURRENDER_EARLY) surr = "提前投降";

            string pay = r[BlackjackRuleConfig.RULE_BLACKJACK_PAYOUT] == BlackjackRuleConfig.BJ_PAYOUT_2_TO_1
                ? "2:1"
                : (r[BlackjackRuleConfig.RULE_SUITED_BJ_PAYS_2_TO_1] != 0 ? "3:2(同花2:1)" : "3:2");
            string peek = r[BlackjackRuleConfig.RULE_DEALER_PEEK] == BlackjackRuleConfig.PEEK_AMERICAN
                ? "美式看牌"
                : (r[BlackjackRuleConfig.RULE_DEALER_PEEK] == BlackjackRuleConfig.PEEK_ENHC ? "欧式不看牌" : "欧式仅输原注");

            return r[BlackjackRuleConfig.RULE_DECK_COUNT].ToString() + "副 " + s17 + " " + das + " " + rsa + " " + surr + " " + pay + " " + peek;
        }

        public static string GetOnOffText(bool on, int lang)
        {
            if (IsChinese(lang)) return on ? "开启" : "关闭";
            return on ? "ON" : "OFF";
        }

        public static string GetSoft17ValueText(bool dealerHitsSoft17, int lang)
        {
            if (IsChinese(lang)) return dealerHitsSoft17 ? "H17 (要牌)" : "S17 (停牌)";
            return dealerHitsSoft17 ? "H17 (Hit)" : "S17 (Stand)";
        }

        public static string GetSurrenderValueText(int surrenderMode, int lang)
        {
            if (IsChinese(lang))
            {
                if (surrenderMode == BlackjackRuleConfig.SURRENDER_NONE) return "禁止";
                if (surrenderMode == BlackjackRuleConfig.SURRENDER_LATE) return "延迟投降";
                return "提前投降";
            }
            if (surrenderMode == BlackjackRuleConfig.SURRENDER_NONE) return "None";
            if (surrenderMode == BlackjackRuleConfig.SURRENDER_LATE) return "Late";
            return "Early";
        }

        public static string GetSuitedBjValueText(bool pays2To1, int lang)
        {
            if (pays2To1) return "2:1";
            return IsChinese(lang) ? "标准" : "Normal";
        }

        public static string GetDoubleRestrictionText(int mode, int lang)
        {
            if (IsChinese(lang))
            {
                if (mode == BlackjackRuleConfig.DOUBLE_ANY_TWO) return "任意两张";
                if (mode == BlackjackRuleConfig.DOUBLE_9_10_11) return "9/10/11点";
                if (mode == BlackjackRuleConfig.DOUBLE_10_11) return "10/11点";
                return "任意张数";
            }
            if (mode == BlackjackRuleConfig.DOUBLE_ANY_TWO) return "Any 2";
            if (mode == BlackjackRuleConfig.DOUBLE_9_10_11) return "9/10/11";
            if (mode == BlackjackRuleConfig.DOUBLE_10_11) return "10/11";
            return "Any #";
        }

        public static string FormatMaxSplitHands(int maxHands, int lang)
        {
            return IsChinese(lang) ? (maxHands.ToString() + " 手") : (maxHands.ToString() + " Hands");
        }

        public static string GetSplitMatchText(bool exactRankOnly, int lang)
        {
            if (IsChinese(lang)) return exactRankOnly ? "仅同点数" : "任意10点牌";
            return exactRankOnly ? "Exact Rank" : "Any 10-Val";
        }

        public static string GetDealerPeekText(int peekMode, int lang)
        {
            if (IsChinese(lang))
            {
                if (peekMode == BlackjackRuleConfig.PEEK_AMERICAN) return "美式看牌";
                if (peekMode == BlackjackRuleConfig.PEEK_ENHC) return "欧式不看牌";
                return "欧式仅输原注";
            }
            if (peekMode == BlackjackRuleConfig.PEEK_AMERICAN) return "American Peek";
            if (peekMode == BlackjackRuleConfig.PEEK_ENHC) return "ENHC";
            return "ENHC (OBO)";
        }

        public static string GetSplit21IsBjText(bool isNaturalBj, int lang)
        {
            if (IsChinese(lang)) return isNaturalBj ? "算黑杰克" : "仅算21点";
            return isNaturalBj ? "Natural BJ" : "21 Only";
        }

        public static string FormatDeckCount(int decks, int lang)
        {
            return IsChinese(lang) ? (decks.ToString() + " 副") : (decks.ToString() + " Decks");
        }

        public static string FormatStatusMessage(string statusKey, string arg, int lang)
        {
            if (string.IsNullOrEmpty(statusKey)) return "";

            if (statusKey == STATUS_TAKE_OWNERSHIP)
                return IsChinese(lang) ? "请先接管牌桌以修改规则。" : "Take dealer ownership to edit rules.";
            if (statusKey == STATUS_FINISH_HAND)
                return IsChinese(lang) ? "请先结束本局再修改规则。" : "Finish current hand before changing rules.";
            if (statusKey == STATUS_SHOE_RESHUFFLED)
                return IsChinese(lang) ? "牌靴已重新洗牌。" : "Shoe reshuffled.";
            if (statusKey == STATUS_LOADED_CLASSIC)
                return IsChinese(lang) ? "已加载经典预设。" : "Loaded Classic preset.";
            if (statusKey == STATUS_LOADED_VEGAS)
                return IsChinese(lang) ? "已加载拉斯维加斯预设。" : "Loaded Vegas preset.";
            if (statusKey == STATUS_LOADED_PRESET)
                return IsChinese(lang)
                    ? ("已加载预设: " + FormatPresetDisplayName(arg, lang))
                    : ("Loaded preset: " + arg);
            if (statusKey == STATUS_SAVED_PRESET)
                return IsChinese(lang) ? ("已保存预设: " + arg) : ("Saved preset: " + arg);
            if (statusKey == STATUS_DELETED_PRESET)
                return IsChinese(lang) ? ("已删除预设: " + arg) : ("Deleted preset: " + arg);
            if (statusKey == STATUS_CANNOT_DELETE_BUILTIN)
                return IsChinese(lang) ? "无法删除经典或拉斯维加斯预设。" : "Cannot delete Classic or Vegas.";

            // Translate known BlackjackRuleConfig validation errors when passed as STATUS_RAW
            if (IsChinese(lang))
            {
                if (arg == "Preset name cannot be empty.") return "预设名称不能为空。";
                if (arg == "Cannot overwrite built-in Classic or Vegas presets.") return "无法覆盖内置经典或拉斯维加斯预设。";
                if (arg == "Maximum number of custom presets reached.") return "自定义预设数量已达上限。";
                if (arg == "Cannot delete built-in Classic or Vegas presets.") return "无法删除内置经典或拉斯维加斯预设。";
                if (arg == "Preset not found.") return "未找到该预设。";
            }

            return arg != null ? arg : "";
        }

        // --- Count Indicator Dynamic Strings ---

        public static string FormatCardsLeft(int remaining, int total, int lang)
        {
            return IsChinese(lang)
                ? ("剩余牌数: " + remaining.ToString() + " / " + total.ToString())
                : ("Cards Left: " + remaining.ToString() + " / " + total.ToString());
        }

        public static string FormatRunningCount(string signedInt, bool shown, int lang)
        {
            if (IsChinese(lang))
            {
                return shown ? ("流水数: " + signedInt) : "流水数: 已隐藏";
            }
            return shown ? ("Running Count: " + signedInt) : "Running Count: HIDDEN";
        }

        public static string FormatTrueCount(string signedTenths, bool shown, int lang)
        {
            if (IsChinese(lang))
            {
                return shown ? ("真数: " + signedTenths) : "真数: 已隐藏";
            }
            return shown ? ("True Count: " + signedTenths) : "True Count: HIDDEN";
        }

        // --- Strategy Wall Dynamic Strings ---

        public static string GetStrategyCellText(int cellCode, int lang)
        {
            if (!IsChinese(lang))
            {
                return BlackjackStrategyAdvisor.GetCellText(cellCode);
            }

            if (cellCode == BlackjackStrategyAdvisor.CELL_STAND) return "停";
            if (cellCode == BlackjackStrategyAdvisor.CELL_DOUBLE) return "倍";
            if (cellCode == BlackjackStrategyAdvisor.CELL_SPLIT_YES) return "分";
            if (cellCode == BlackjackStrategyAdvisor.CELL_SPLIT_NO) return "不";
            if (cellCode == BlackjackStrategyAdvisor.CELL_SURRENDER) return "降";
            return "要";
        }

        public static string FormatStrategyHeader(string presetName, int[] rules, float tc, string signedTrueTenths, int lang)
        {
            if (rules == null) return "";

            int surrMode = rules[BlackjackRuleConfig.RULE_SURRENDER];
            int decks = rules[BlackjackRuleConfig.RULE_DECK_COUNT];

            if (IsChinese(lang))
            {
                string s17 = rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0 ? "软17要" : "软17停";
                string das = rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0 ? "分后加倍" : "分后禁倍";
                string surrStr = surrMode == BlackjackRuleConfig.SURRENDER_EARLY
                    ? "提前投降"
                    : (surrMode == BlackjackRuleConfig.SURRENDER_LATE ? "延迟投降" : "禁投降");

                string insText;
                if (rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] == 0)
                {
                    insText = "保险: 关闭";
                }
                else
                {
                    int insAct = BlackjackStrategyAdvisor.GetBestInsuranceAction(rules, tc);
                    insText = insAct == BlackjackStrategyAdvisor.ACTION_INSURANCE_YES ? "保险/等额: 买" : "保险/等额: 不买";
                }

                return "规则: " + FormatPresetDisplayName(presetName, lang) + " (" + s17 + ", " + das + ", " + surrStr + ", " + decks + "副)"
                    + "  |  真数: " + signedTrueTenths
                    + "  |  " + insText;
            }

            string enS17 = rules[BlackjackRuleConfig.RULE_DEALER_HITS_SOFT_17] != 0 ? "H17" : "S17";
            string enDas = rules[BlackjackRuleConfig.RULE_ALLOW_DOUBLE_AFTER_SPLIT] != 0 ? "DAS" : "NDAS";
            string enSurr = surrMode == BlackjackRuleConfig.SURRENDER_EARLY
                ? "ES"
                : (surrMode == BlackjackRuleConfig.SURRENDER_LATE ? "LS" : "NoSUR");

            string enIns;
            if (rules[BlackjackRuleConfig.RULE_ALLOW_INSURANCE] == 0)
            {
                enIns = "Ins: OFF";
            }
            else
            {
                int insAct = BlackjackStrategyAdvisor.GetBestInsuranceAction(rules, tc);
                enIns = insAct == BlackjackStrategyAdvisor.ACTION_INSURANCE_YES ? "Ins/Even$: TAKE" : "Ins/Even$: NO";
            }

            return "Rule: " + presetName + " (" + enS17 + ", " + enDas + ", " + enSurr + ", " + decks + "D)"
                + "  |  TC: " + signedTrueTenths
                + "  |  " + enIns;
        }

        // --- Player Action UI & Cut Deck Visual Dynamic Strings ---

        public static string GetInsuranceOrEvenMoneyText(bool isBlackjack, int lang)
        {
            if (IsChinese(lang)) return isBlackjack ? "等额赔付" : "买保险";
            return isBlackjack ? "Even Money" : "Insurance";
        }

        public static string FormatPhaseStatusCut(bool isMyCut, int lang)
        {
            if (IsChinese(lang)) return isMyCut ? "请切牌以开始" : "等待切牌...";
            return isMyCut ? "Cut the Deck to Start" : "Waiting for Deck Cut...";
        }

        public static string GetPhaseStatusEarlySurrender(int lang)
        {
            return IsChinese(lang) ? "是否提前投降？" : "Early Surrender?";
        }

        public static string GetPhaseStatusInsurance(int lang)
        {
            return IsChinese(lang) ? "庄家明牌A：买保险？" : "Dealer Ace: Insurance?";
        }

        public static string FormatPhaseStatusPlayerTurn(bool myTurn, int handOneBased, int totalHands, int lang)
        {
            if (IsChinese(lang))
            {
                return myTurn
                    ? ("第 " + handOneBased.ToString() + "/" + totalHands.ToString() + " 手牌回合")
                    : "等待中...";
            }
            return myTurn
                ? ("Hand " + handOneBased.ToString() + "/" + totalHands.ToString() + " Turn")
                : "Waiting...";
        }

        public static string GetPhaseStatusDealerTurn(int lang)
        {
            return IsChinese(lang) ? "庄家回合..." : "Dealer Playing...";
        }

        public static string FormatHandSummaryEntry(int handOneBased, int total, bool isActiveMarker, bool surrendered, bool busted, bool doubled, int lang)
        {
            string marker = isActiveMarker ? "*" : "";
            string state = "";
            if (IsChinese(lang))
            {
                if (surrendered) state = " 投降";
                else if (busted) state = " 爆牌";
                else if (doubled) state = " 加倍";
                return marker + "手" + handOneBased.ToString() + ":" + total.ToString() + state;
            }

            if (surrendered) state = " SURR";
            else if (busted) state = " BUST";
            else if (doubled) state = " 2x";
            return marker + "H" + handOneBased.ToString() + ":" + total.ToString() + state;
        }

        public static string FormatCutDeckPrompt(bool isLocalCutter, int seatOneBased, int lang)
        {
            if (IsChinese(lang))
            {
                return isLocalCutter
                    ? "切牌\n点击牌间位置（从左到右）"
                    : ("等待玩家 " + seatOneBased.ToString() + " 切牌...");
            }
            return isLocalCutter
                ? "CUT THE DECK\nClick between cards (left to right)"
                : ("Waiting for Player " + seatOneBased.ToString() + " to cut...");
        }
    }
}
