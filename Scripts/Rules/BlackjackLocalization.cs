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
    /// Centralized 4-language localization (EN / ZH-CN / JA / KO) with authentic
    /// casino blackjack terminology for all VRCBlackjack UI surfaces.
    /// Pure UdonSharp-compatible static class (no generics, Dictionary, or LINQ).
    /// </summary>
    public static class BlackjackLocalization
    {
        public const int LANG_EN = 0;
        public const int LANG_ZH_CN = 1;
        public const int LANG_JA = 2;
        public const int LANG_KO = 3;
        public const int LANG_COUNT = 4;

        public const string STATUS_NONE = "";
        public const string STATUS_SETTINGS_LOCKED = "settings_locked";
        public const string STATUS_TAKE_OWNERSHIP = "take_ownership";
        public const string STATUS_FINISH_HAND = "finish_hand";
        public const string STATUS_SHOE_RESHUFFLED = "shoe_reshuffled";
        public const string STATUS_LOADED_CLASSIC = "loaded_classic";
        public const string STATUS_LOADED_VEGAS = "loaded_vegas";
        public const string STATUS_LOADED_PRESET = "loaded_preset";
        public const string STATUS_SAVED_PRESET = "saved_preset";
        public const string STATUS_DELETED_PRESET = "deleted_preset";
        public const string STATUS_CANNOT_DELETE_BUILTIN = "cannot_delete_builtin";
        public const string STATUS_LEAVE_OTHER_GAME = "leave_other_game";
        public const string STATUS_RAW = "raw";

        public static int ClampLanguage(int lang)
        {
            if (lang < 0 || lang >= LANG_COUNT) return LANG_EN;
            return lang;
        }

        public static int ResolveLanguageFromCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return LANG_EN;
            string lower = code.ToLower();
            if (lower.StartsWith("zh")) return LANG_ZH_CN;
            if (lower.StartsWith("ja")) return LANG_JA;
            if (lower.StartsWith("ko")) return LANG_KO;
            return LANG_EN;
        }

        private static string Pick(int lang, string en, string zh, string ja, string ko)
        {
            if (lang == LANG_ZH_CN) return zh;
            if (lang == LANG_JA) return ja;
            if (lang == LANG_KO) return ko;
            return en;
        }

        public static string FormatPresetDisplayName(string presetName, int lang)
        {
            if (string.IsNullOrEmpty(presetName)) return "";
            if (presetName == BlackjackRuleConfig.PRESET_CLASSIC_NAME)
                return Pick(lang, "Classic", "经典", "クラシック", "클래식");
            if (presetName == BlackjackRuleConfig.PRESET_VEGAS_NAME)
                return Pick(lang, "Vegas", "拉斯维加斯", "ベガス", "라스베이거스");
            if (presetName == "Custom")
                return Pick(lang, "Custom", "自定义", "カスタム", "사용자 지정");
            return presetName;
        }

        public static string FormatStatusMessage(string statusKey, string param, int lang)
        {
            if (string.IsNullOrEmpty(statusKey)) return "";
            if (statusKey == STATUS_SETTINGS_LOCKED)
                return Pick(lang, "Table settings are locked.", "牌桌设置已锁定。", "テーブル設定はロックされています。", "테이블 설정이 잠겨 있습니다.");
            if (statusKey == STATUS_TAKE_OWNERSHIP)
                return Pick(lang, "Take dealer ownership to edit rules.", "请先接管庄家权限再修改规则。", "ルール変更にはディーラー権限が必要です。", "규칙을 변경하려면 딜러 권한을 가져오세요.");
            if (statusKey == STATUS_FINISH_HAND)
                return Pick(lang, "Finish current hand before changing rules.", "请先完成本局再修改规则。", "現在のハンド終了後に変更してください。", "현재 핸드가 끝난 뒤 변경하세요.");
            if (statusKey == STATUS_SHOE_RESHUFFLED)
                return Pick(lang, "Shoe reshuffled.", "已重新洗牌。", "シューをリシャッフルしました。", "슈를 다시 섞었습니다.");
            if (statusKey == STATUS_LOADED_CLASSIC)
                return Pick(lang, "Loaded Classic preset.", "已加载经典预设。", "クラシックを読み込みました。", "클래식 프리셋을 불러왔습니다.");
            if (statusKey == STATUS_LOADED_VEGAS)
                return Pick(lang, "Loaded Vegas preset.", "已加载拉斯维加斯预设。", "ベガスを読み込みました。", "라스베이거스 프리셋을 불러왔습니다.");
            if (statusKey == STATUS_LOADED_PRESET)
                return Pick(lang, "Loaded preset: ", "已加载预设：", "読込済: ", "불러옴: ") + (param != null ? param : "");
            if (statusKey == STATUS_SAVED_PRESET)
                return Pick(lang, "Saved preset: ", "已保存预设：", "保存済: ", "저장됨: ") + (param != null ? param : "");
            if (statusKey == STATUS_DELETED_PRESET)
                return Pick(lang, "Deleted preset: ", "已删除预设：", "削除済: ", "삭제됨: ") + (param != null ? param : "");
            if (statusKey == STATUS_CANNOT_DELETE_BUILTIN)
                return Pick(lang, "Cannot delete Classic or Vegas.", "不能删除内置预设。", "組み込みプリセットは削除できません。", "기본 프리셋은 삭제할 수 없습니다.");
            if (statusKey == STATUS_LEAVE_OTHER_GAME)
                return Pick(lang, "Leave your current game first.", "请先离开当前游戏。", "先に現在のゲームを離れてください。", "먼저 현재 게임을 나가 주세요.");
            return param != null ? param : statusKey;
        }

        public static string TranslateStaticText(string englishKey, int lang)
        {
            if (string.IsNullOrEmpty(englishKey)) return "";
            if (lang == LANG_EN) return englishKey;

            // Player Actions & Common UI
            if (englishKey == "NEXT HAND") return Pick(lang, englishKey, "下一局", "次のハンド", "다음 핸드");
            if (englishKey == "Hit Me") return Pick(lang, englishKey, "要牌", "ヒット", "히트");
            if (englishKey == "Stand") return Pick(lang, englishKey, "停牌", "スタンド", "스탠드");
            if (englishKey == "Split") return Pick(lang, englishKey, "分牌", "スプリット", "스플릿");
            if (englishKey == "Double") return Pick(lang, englishKey, "加倍", "ダブル", "더블");
            if (englishKey == "Surrender") return Pick(lang, englishKey, "投降", "サレンダー", "서렌더");
            if (englishKey == "Play Hand") return Pick(lang, englishKey, "继续本局", "続行", "계속 진행");
            if (englishKey == "Insurance") return Pick(lang, englishKey, "买保险", "インシュランス", "인슈어런스");
            if (englishKey == "Even Money") return Pick(lang, englishKey, "等额赔付", "イーブンマネー", "이븐 머니");
            if (englishKey == "No Ins") return Pick(lang, englishKey, "不买保险", "保険なし", "거절");
            if (englishKey == "Join Game") return Pick(lang, englishKey, "加入游戏", "参加する", "게임 참가");
            if (englishKey == "LEAVE GAME") return Pick(lang, englishKey, "离开游戏", "席を立つ", "게임 나가기");
            if (englishKey == "CUT") return Pick(lang, englishKey, "切牌", "カット", "컷");
            if (englishKey == "Start Game") return Pick(lang, englishKey, "开始游戏", "ゲーム開始", "게임 시작");
            if (englishKey == "Take Control of Table") return Pick(lang, englishKey, "接管牌桌", "テーブルを引継", "테이블 제어권");
            if (englishKey == "Reset Table") return Pick(lang, englishKey, "重置牌桌", "リセット", "테이블 초기화");
            if (englishKey == "Reset Chips") return Pick(lang, englishKey, "重置筹码", "チップ初期化", "칩 초기화");
            if (englishKey == "Helpers") return Pick(lang, englishKey, "点数提示", "合計表示", "합계 표시");
            if (englishKey == "Use Chips") return Pick(lang, englishKey, "启用筹码", "チップ使用", "칩 사용");
            if (englishKey == "Bust") return Pick(lang, englishKey, "爆牌", "バスト", "버스트");
            if (englishKey == "Current Bet") return Pick(lang, englishKey, "当前下注", "ベット額", "현재 베팅");
            if (englishKey == "Total Chips") return Pick(lang, englishKey, "总筹码", "所持チップ", "보유 칩");
            if (englishKey == "Win") return Pick(lang, englishKey, "获胜", "勝利", "승리");
            if (englishKey == "Lost") return Pick(lang, englishKey, "输了", "敗北", "패배");
            if (englishKey == "Draw") return Pick(lang, englishKey, "平局", "引き分け", "무승부");

            // Count Indicator Panel
            if (englishKey == "SHOE & COUNT") return Pick(lang, englishKey, "牌靴与算牌", "シュー・カウント", "슈 & 카운트");
            if (englishKey == "HIDE COUNTS") return Pick(lang, englishKey, "隐藏计数", "カウント非表示", "카운트 숨기기");
            if (englishKey == "SHOW COUNTS") return Pick(lang, englishKey, "显示计数", "カウント表示", "카운트 표시");

            // Rules Panel Static
            if (englishKey == "BLACKJACK RULES & PRESETS") return Pick(lang, englishKey, "21点规则与预设", "ブラックジャック ルール", "블랙잭 규칙 & 프리셋");
            if (englishKey == "HIDE RULES PANEL") return Pick(lang, englishKey, "隐藏规则面板", "ルール非表示", "규칙 패널 숨기기");
            if (englishKey == "SHOW RULES PANEL") return Pick(lang, englishKey, "显示规则面板", "ルール表示", "규칙 패널 표시");
            if (englishKey == "RESHUFFLE SHOE") return Pick(lang, englishKey, "重新洗牌", "リシャッフル", "슈 다시 섞기");
            if (englishKey == "CLASSIC") return Pick(lang, englishKey, "经典", "クラシック", "클래식");
            if (englishKey == "VEGAS") return Pick(lang, englishKey, "拉斯维加斯", "ベガス", "라스베이거스");
            if (englishKey == "LOAD") return Pick(lang, englishKey, "加载", "読込", "불러오기");
            if (englishKey == "DEL") return Pick(lang, englishKey, "删除", "削除", "삭제");
            if (englishKey == "SAVE PRESET") return Pick(lang, englishKey, "保存预设", "保存", "프리셋 저장");
            if (englishKey == "Enter preset name...") return Pick(lang, englishKey, "输入预设名称...", "プリセット名...", "프리셋 이름...");

            // Rule Labels (20 Rules)
            if (englishKey == "Dealer Soft 17") return Pick(lang, englishKey, "庄家软17", "ディーラーS17", "딜러 소프트17");
            if (englishKey == "Resplit Aces") return Pick(lang, englishKey, "A可再分牌", "A再スプリット", "A 재스플릿");
            if (englishKey == "Double Split Aces") return Pick(lang, englishKey, "分A后加倍", "A分割後ダブル", "분할 A 더블");
            if (englishKey == "Hit Split Aces") return Pick(lang, englishKey, "分A后要牌", "A分割後ヒット", "분할 A 히트");
            if (englishKey == "Surrender") return Pick(lang, englishKey, "投降", "サレンダー", "서렌더");
            if (englishKey == "Surrender After Split") return Pick(lang, englishKey, "分牌后投降", "分割後サレンダー", "스플릿 후 서렌더");
            if (englishKey == "Surrender vs Ace") return Pick(lang, englishKey, "对A投降", "対Aサレンダー", "A 상대 서렌더");
            if (englishKey == "Blackjack Payout") return Pick(lang, englishKey, "黑杰克赔率", "BJ配当", "블랙잭 배당");
            if (englishKey == "Suited BJ Pays 2:1") return Pick(lang, englishKey, "同花BJ 2:1", "同スートBJ 2:1", "수티드 BJ 2:1");
            if (englishKey == "Deck Count") return Pick(lang, englishKey, "牌副数", "デッキ数", "덱 수");
            if (englishKey == "Double After Split") return Pick(lang, englishKey, "分牌后加倍", "DAS", "스플릿 후 더블");
            if (englishKey == "Double Allowed") return Pick(lang, englishKey, "加倍条件", "ダブル制限", "더블 제한");
            if (englishKey == "Max Split Hands") return Pick(lang, englishKey, "最多分牌数", "最大分割数", "최대 스플릿");
            if (englishKey == "Split Match") return Pick(lang, englishKey, "分牌条件", "分割一致", "스플릿 조건");
            if (englishKey == "Dealer Peek") return Pick(lang, englishKey, "庄家窥牌", "ピーク方式", "딜러 피크");
            if (englishKey == "Insurance / Even $") return Pick(lang, englishKey, "保险/等额赔付", "インシュランス", "인슈어런스");
            if (englishKey == "5-Card Charlie") return Pick(lang, englishKey, "五小龙", "5カードチャーリー", "5카드 찰리");
            if (englishKey == "Split 21 is BJ") return Pick(lang, englishKey, "分牌21算BJ", "分割21をBJ扱い", "스플릿21 BJ인정");
            if (englishKey == "Penetration") return Pick(lang, englishKey, "切牌深度", "ペネトレーション", "페네트레이션");
            if (englishKey == "Thinking Timeout") return Pick(lang, englishKey, "思考时限", "思考時間", "생각 시간");

            // Strategy Wall
            if (englishKey == "BASIC STRATEGY & COUNT DEVIATIONS")
                return Pick(lang, englishKey, "基本策略与算牌偏移表", "ベーシックストラテジー＆偏差表", "베이직 스트래티지 & 편차표");
            if (englishKey == "HIDE STRATEGY CHART") return Pick(lang, englishKey, "隐藏策略表", "ストラテジー非表示", "전략표 숨기기");
            if (englishKey == "SHOW STRATEGY CHART") return Pick(lang, englishKey, "显示策略表", "ストラテジー表示", "전략표 표시");
            if (englishKey == "HARD TOTALS") return Pick(lang, englishKey, "硬牌", "ハードハンド", "하드 토탈");
            if (englishKey == "SOFT TOTALS") return Pick(lang, englishKey, "软牌", "ソフトハンド", "소프트 토탈");
            if (englishKey == "PAIR SPLITS") return Pick(lang, englishKey, "对子分牌", "ペア分割", "페어 스플릿");
            if (englishKey == "H = Hit") return Pick(lang, englishKey, "H = 要牌", "H = ヒット", "H = 히트");
            if (englishKey == "S = Stand") return Pick(lang, englishKey, "S = 停牌", "S = スタンド", "S = 스탠드");
            if (englishKey == "D = Double") return Pick(lang, englishKey, "D = 加倍", "D = ダブル", "D = 더블");
            if (englishKey == "Y = Split") return Pick(lang, englishKey, "Y = 分牌", "Y = スプリット", "Y = 스플릿");
            if (englishKey == "N = Don't Split") return Pick(lang, englishKey, "N = 不分", "N = 分割しない", "N = 스플릿 안 함");
            if (englishKey == "SUR = Surrender") return Pick(lang, englishKey, "SUR = 投降", "SUR = サレンダー", "SUR = 서렌더");
            if (englishKey == "OWNER STALLED:\nTAKE OVER & RESET")
                return Pick(lang, englishKey, "房主超时：\n接管并重置", "親応答なし:\n引継＆リセット", "호스트 무응답:\n인계 및 초기화");

            return englishKey;
        }

        public static string FormatActivePreset(string presetName, int lang)
        {
            string display = FormatPresetDisplayName(presetName, lang);
            return Pick(lang, "Active: ", "当前预设：", "適用中: ", "적용 중: ") + display;
        }

        public static string FormatShoeStatus(int remaining, int total, bool needsCut, bool wasBurned, int lang)
        {
            string text = Pick(lang, "Shoe: ", "牌靴：", "シュー: ", "슈: ") + remaining + "/" + total;
            if (needsCut) text += Pick(lang, " (Needs Cut)", "（待切牌）", " (カット待ち)", " (컷 필요)");
            else if (wasBurned) text += Pick(lang, " (Burned 1)", "（已销1张）", " (バーン済)", " (번 1장)");
            return text;
        }

        public static string FormatOnOff(bool on, int lang)
        {
            return on ? Pick(lang, "ON", "开启", "ON", "켜짐") : Pick(lang, "OFF", "关闭", "OFF", "꺼짐");
        }

        public static string FormatSoft17(bool h17, int lang)
        {
            return h17
                ? Pick(lang, "H17 (Hit)", "H17（要牌）", "H17 (ヒット)", "H17 (히트)")
                : Pick(lang, "S17 (Stand)", "S17（停牌）", "S17 (スタンド)", "S17 (스탠드)");
        }

        public static string FormatSurrender(int mode, int lang)
        {
            if (mode == BlackjackRuleConfig.SURRENDER_NONE) return Pick(lang, "None", "禁止", "なし", "불가");
            if (mode == BlackjackRuleConfig.SURRENDER_LATE) return Pick(lang, "Late", "晚投降", "レイト", "레이트");
            return Pick(lang, "Early", "早投降", "アーリー", "얼리");
        }

        public static string FormatSuitedBj(bool suited2to1, int lang)
        {
            return suited2to1 ? "2:1" : Pick(lang, "Normal", "普通", "通常", "기본");
        }

        public static string FormatDoubleRestriction(int mode, int lang)
        {
            if (mode == BlackjackRuleConfig.DOUBLE_ANY_TWO) return Pick(lang, "Any 2", "任意两张", "任意2枚", "아무 2장");
            if (mode == BlackjackRuleConfig.DOUBLE_9_10_11) return "9/10/11";
            if (mode == BlackjackRuleConfig.DOUBLE_10_11) return "10/11";
            return Pick(lang, "Any #", "不限张数", "枚数無制限", "장수 무관");
        }

        public static string FormatMaxSplitHands(int maxHands, int lang)
        {
            return maxHands + Pick(lang, " Hands", " 手", " ハンド", " 핸드");
        }

        public static string FormatSplitMatch(bool exactRank, int lang)
        {
            return exactRank
                ? Pick(lang, "Exact Rank", "同点数牌", "同ランクのみ", "동일 랭크")
                : Pick(lang, "Any 10-Val", "任意10点牌", "10点同士可", "10점 동일");
        }

        public static string FormatDealerPeek(int peek, int lang)
        {
            if (peek == BlackjackRuleConfig.PEEK_AMERICAN) return Pick(lang, "American Peek", "美式窥牌", "アメリカン", "아메리칸 피크");
            if (peek == BlackjackRuleConfig.PEEK_ENHC) return Pick(lang, "ENHC", "欧式无暗牌", "ENHC", "ENHC");
            return Pick(lang, "ENHC (OBO)", "欧式(OBO)", "ENHC (OBO)", "ENHC (OBO)");
        }

        public static string FormatSplit21(bool isBj, int lang)
        {
            return isBj
                ? Pick(lang, "Natural BJ", "算黑杰克", "BJ扱い", "BJ 인정")
                : Pick(lang, "21 Only", "普通21点", "21点のみ", "21점만");
        }

        public static string FormatDeckCount(int decks, int lang)
        {
            return decks + Pick(lang, " Decks", " 副", " デッキ", " 덱");
        }

        public static string FormatTimeout(int seconds, int lang)
        {
            if (seconds <= 0) return Pick(lang, "Off", "不限时", "なし", "해제");
            return seconds + Pick(lang, "s", "秒", "秒", "초");
        }

        public static string FormatCardsLeft(int remaining, int total, int lang)
        {
            return Pick(lang, "Cards Left: ", "剩余牌数：", "残り枚数: ", "남은 카드: ") + remaining + " / " + total;
        }

        public static string FormatRunningCount(int running, bool show, int lang)
        {
            if (!show) return Pick(lang, "Running Count: HIDDEN", "流水数：已隐藏", "ランニング: 非表示", "러닝 카운트: 숨김");
            string s = running > 0 ? "+" + running : running.ToString();
            return Pick(lang, "Running Count: ", "流水数：", "ランニング: ", "러닝 카운트: ") + s;
        }

        public static string FormatTrueCount(string signedTenths, bool show, int lang)
        {
            if (!show) return Pick(lang, "True Count: HIDDEN", "真数：已隐藏", "トゥルー: 非表示", "트루 카운트: 숨김");
            return Pick(lang, "True Count: ", "真数：", "トゥルー: ", "트루 카운트: ") + signedTenths;
        }

        public static string FormatCutPrompt(bool isLocalCutter, int seatNum, int lang)
        {
            if (isLocalCutter)
                return Pick(lang, "CUT THE DECK\nClick between cards (left to right)", "切牌\n请从左至右点击牌间切牌", "カット\n左右のカード間をクリック", "컷\n카드 사이를 클릭하세요");
            return Pick(lang, "Waiting for Player " + (seatNum + 1) + " to cut...", "等待玩家 " + (seatNum + 1) + " 切牌...", "プレイヤー " + (seatNum + 1) + " のカット待ち...", "플레이어 " + (seatNum + 1) + " 컷 대기 중...");
        }

        public static string FormatPhaseStatus(int phase, bool isMyCut, bool myTurn, int curHand, int totalHands, int lang)
        {
            if (phase == 7) // PHASE_CUT_DECK
                return isMyCut
                    ? Pick(lang, "Cut the Deck to Start", "请切牌开始本局", "カットして開始", "컷하여 시작")
                    : Pick(lang, "Waiting for Deck Cut...", "等待切牌...", "カット待ち...", "컷 대기 중...");
            if (phase == 2) // PHASE_EARLY_SURRENDER
                return Pick(lang, "Early Surrender?", "是否早投降？", "アーリーサレンダー？", "얼리 서렌더?");
            if (phase == 3) // PHASE_INSURANCE
                return Pick(lang, "Dealer Ace: Insurance?", "庄家明牌A：买保险？", "インシュランスしますか？", "딜러 A: 인슈어런스?");
            if (phase == 4) // PHASE_PLAYER_TURNS
            {
                if (myTurn)
                    return Pick(lang, "Hand " + (curHand + 1) + "/" + totalHands + " Turn", "第 " + (curHand + 1) + "/" + totalHands + " 手行动", "ハンド " + (curHand + 1) + "/" + totalHands, "핸드 " + (curHand + 1) + "/" + totalHands + " 차례");
                return Pick(lang, "Waiting...", "等待中...", "待機中...", "대기 중...");
            }
            if (phase == 5) // PHASE_DEALER_TURN
                return Pick(lang, "Dealer Playing...", "庄家开牌中...", "ディーラー進行中...", "딜러 진행 중...");
            return "";
        }

        public static string FormatStrategyHeader(string presetName, string s17, string das, string surrStr, int decks, string tcStr, bool insEnabled, bool insTake, int lang)
        {
            string displayPreset = FormatPresetDisplayName(presetName, lang);
            string insText;
            if (!insEnabled)
                insText = Pick(lang, "Ins: OFF", "保险：关闭", "保険: OFF", "보험: 꺼짐");
            else if (insTake)
                insText = Pick(lang, "Ins/Even$: TAKE", "保险/等额：买", "保険: 買う", "보험: 선택");
            else
                insText = Pick(lang, "Ins/Even$: NO", "保险/等额：不买", "保険: 買わない", "보험: 거절");

            return Pick(lang, "Rule: ", "规则：", "ルール: ", "규칙: ") + displayPreset + " (" + s17 + ", " + das + ", " + surrStr + ", " + decks + "D)  |  TC: " + tcStr + "  |  " + insText;
        }
    }
}
