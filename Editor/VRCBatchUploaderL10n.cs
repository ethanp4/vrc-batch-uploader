// VRCBatchUploaderL10n.cs
// Localization system for VRC Batch Upload Tool v1.6.0
// Supported languages: Chinese (简体中文) / Japanese (日本語) / English / Korean (한국어)

using UnityEditor;

namespace VRCBatchUploader
{
    public enum AppLanguage
    {
        Chinese  = 0,   // 简体中文
        Japanese = 1,   // 日本語
        English  = 2,   // English
        Korean   = 3    // 한국어
    }

    /// <summary>
    /// Static localization table.
    /// All UI-visible strings are sourced from here so that adding a new
    /// language only requires extending the switch expressions below.
    /// </summary>
    public static class L10n
    {
        private const string PrefsKey = "VRCBatchUploader_Language";

        private static AppLanguage _lang = AppLanguage.Chinese;

        public static AppLanguage Language
        {
            get => _lang;
            set { _lang = value; EditorPrefs.SetInt(PrefsKey, (int)value); }
        }

        /// <summary>Call once on window enable to restore the last-saved language.</summary>
        public static void LoadFromPrefs()
        {
            _lang = (AppLanguage)EditorPrefs.GetInt(PrefsKey, (int)AppLanguage.Chinese);
        }

        // ── Language picker UI ────────────────────────────────────────────────
        public static string[] LanguageDisplayNames => new[] { "简体中文", "日本語", "English", "한국어" };

        // ── Window / Header ───────────────────────────────────────────────────
        public static string WindowTitle => _lang switch {
            AppLanguage.Japanese => "VRC バッチアップロード",
            AppLanguage.English  => "VRC Batch Upload",
            AppLanguage.Korean   => "VRC 일괄 업로드",
            _                    => "VRC 批量上传"
        };

        public static string HeaderTitle => _lang switch {
            AppLanguage.Japanese => "VRC バッチアップローダー",
            AppLanguage.English  => "VRC Batch Upload Tool",
            AppLanguage.Korean   => "VRC 일괄 업로드 도구",
            _                    => "VRC 批量上传工具"
        };

        // ── Tabs ──────────────────────────────────────────────────────────────
        public static string TabQueue => _lang switch {
            AppLanguage.Japanese => "キュー",
            AppLanguage.English  => "Queue",
            AppLanguage.Korean   => "대기열",
            _                    => "队列"
        };

        public static string TabLog => _lang switch {
            AppLanguage.Japanese => "ログ",
            AppLanguage.English  => "Log",
            AppLanguage.Korean   => "로그",
            _                    => "日志"
        };

        public static string TabSettings => _lang switch {
            AppLanguage.Japanese => "設定",
            AppLanguage.English  => "Settings",
            AppLanguage.Korean   => "설정",
            _                    => "设置"
        };

        // ── Toolbar buttons ───────────────────────────────────────────────────
        public static string BtnResume => _lang switch {
            AppLanguage.Japanese => "▶ 再開",
            AppLanguage.English  => "▶ Resume",
            AppLanguage.Korean   => "▶ 재개",
            _                    => "▶ 继续"
        };

        public static string BtnPause => _lang switch {
            AppLanguage.Japanese => "⏸ 一時停止",
            AppLanguage.English  => "⏸ Pause",
            AppLanguage.Korean   => "⏸ 일시정지",
            _                    => "⏸ 暂停"
        };

        public static string BtnStop => _lang switch {
            AppLanguage.Japanese => "■ 停止",
            AppLanguage.English  => "■ Stop",
            AppLanguage.Korean   => "■ 중지",
            _                    => "■ 停止"
        };

        public static string BtnStartUpload => _lang switch {
            AppLanguage.Japanese => "▶ アップロード開始",
            AppLanguage.English  => "▶ Start Upload",
            AppLanguage.Korean   => "▶ 업로드 시작",
            _                    => "▶ 开始上传"
        };

        public static string BtnScanScene => _lang switch {
            AppLanguage.Japanese => "シーンスキャン",
            AppLanguage.English  => "Scan Scene",
            AppLanguage.Korean   => "씬 스캔",
            _                    => "扫描场景"
        };

        public static string BtnRetryFailed => _lang switch {
            AppLanguage.Japanese => "↺ 失敗を再試行",
            AppLanguage.English  => "↺ Retry Failed",
            AppLanguage.Korean   => "↺ 실패 재시도",
            _                    => "↺ 重试失败"
        };

        public static string ToggleOnlyChanged => _lang switch {
            AppLanguage.Japanese => "変更分のみ",
            AppLanguage.English  => "Changed Only",
            AppLanguage.Korean   => "변경분만",
            _                    => "仅上传更改"
        };

        public static string TipOnlyChanged => _lang switch {
            AppLanguage.Japanese => "前回のアップロードから変更のないアバターをスキップします。オフにすると待機中のものをすべてアップロードします。",
            AppLanguage.English  => "Skips avatars that are the same as when they were last uploaded. Turn it off to upload everything that is waiting.",
            AppLanguage.Korean   => "마지막 업로드 이후 변경되지 않은 아바타를 건너뜁니다. 끄면 대기 중인 모든 아바타를 업로드합니다.",
            _                    => "跳过自上次上传后没有更改的模型。关闭后会上传所有等待中的模型。"
        };

        public static string MsgNothingChanged => _lang switch {
            AppLanguage.Japanese => "前回のアップロードから変更されたアバターはありません。",
            AppLanguage.English  => "No avatar has changed since it was last uploaded.",
            AppLanguage.Korean   => "마지막 업로드 이후 변경된 아바타가 없습니다.",
            _                    => "自上次上传后没有模型发生更改。"
        };

        public static string StatusUnchanged => _lang switch {
            AppLanguage.Japanese => "変更なし",
            AppLanguage.English  => "Unchanged, skipped",
            AppLanguage.Korean   => "변경 없음",
            _                    => "无更改，已跳过"
        };

        public static string LblWillSkip => _lang switch {
            AppLanguage.Japanese => "変更なし、スキップされます",
            AppLanguage.English  => "Unchanged, will be skipped",
            AppLanguage.Korean   => "변경 없음, 건너뜁니다",
            _                    => "无更改，将跳过"
        };

        public static string LblWillUpload => _lang switch {
            AppLanguage.Japanese => "変更あり、アップロードされます",
            AppLanguage.English  => "Changed, will be uploaded",
            AppLanguage.Korean   => "변경됨, 업로드됩니다",
            _                    => "有更改，将上传"
        };

        public static string LblWillUploadNew => _lang switch {
            AppLanguage.Japanese => "新規、アップロードされます",
            AppLanguage.English  => "New, will be uploaded",
            AppLanguage.Korean   => "신규, 업로드됩니다",
            _                    => "新模型，将上传"
        };

        public static string LblCheckingChanges(string name) => _lang switch {
            AppLanguage.Japanese => $"変更を確認中: {name}",
            AppLanguage.English  => $"Checking for changes: {name}",
            AppLanguage.Korean   => $"변경 사항 확인 중: {name}",
            _                    => $"正在检查更改: {name}"
        };

        public static string BtnResetAll => _lang switch {
            AppLanguage.Japanese => "↺ すべてリセット",
            AppLanguage.English  => "↺ Reset All",
            AppLanguage.Korean   => "↺ 전체 초기화",
            _                    => "↺ 全部重置"
        };

        public static string BtnClearQueue => _lang switch {
            AppLanguage.Japanese => "キューをクリア",
            AppLanguage.English  => "Clear Queue",
            AppLanguage.Korean   => "대기열 비우기",
            _                    => "清空队列"
        };

        public static string BtnExportLog => _lang switch {
            AppLanguage.Japanese => "ログ出力",
            AppLanguage.English  => "Export Log",
            AppLanguage.Korean   => "로그 내보내기",
            _                    => "导出日志"
        };

        public static string BtnClear => _lang switch {
            AppLanguage.Japanese => "クリア",
            AppLanguage.English  => "Clear",
            AppLanguage.Korean   => "비우기",
            _                    => "清空"
        };

        public static string BtnCancel => _lang switch {
            AppLanguage.Japanese => "キャンセル",
            AppLanguage.English  => "Cancel",
            AppLanguage.Korean   => "취소",
            _                    => "取消"
        };

        public static string LblConfirm => _lang switch {
            AppLanguage.Japanese => "確認?",
            AppLanguage.English  => "Confirm?",
            AppLanguage.Korean   => "확인?",
            _                    => "确认?"
        };

        // ── Drop zone ─────────────────────────────────────────────────────────
        public static string DropZoneIdle => _lang switch {
            AppLanguage.Japanese =>
                "Avatar をここにドラッグ（Hierarchy または Project Prefab、非アクティブも可）",
            AppLanguage.English =>
                "Drag Avatar here  (Hierarchy object or Project Prefab, including inactive)",
            AppLanguage.Korean =>
                "여기에 Avatar를 드래그하세요 (Hierarchy 오브젝트 또는 Project Prefab, 비활성 포함)",
            _ =>
                "将 Avatar 拖入此处（Hierarchy 场景对象 或 Project Prefab，含未激活）"
        };

        public static string DropZoneReady => _lang switch {
            AppLanguage.Japanese => "マウスを放してキューに追加 ↓",
            AppLanguage.English  => "Release to add to queue ↓",
            AppLanguage.Korean   => "마우스를 놓으면 대기열에 추가됩니다 ↓",
            _                    => "松开鼠标，添加到队列 ↓"
        };

        // ── Queue tab ─────────────────────────────────────────────────────────
        public static string EmptyQueue => _lang switch {
            AppLanguage.Japanese =>
                "キューが空です\nHierarchy または Project から Avatar を上のエリアにドラッグしてください",
            AppLanguage.English =>
                "Queue is empty\nDrag an Avatar from Hierarchy or Project into the area above",
            AppLanguage.Korean =>
                "대기열이 비어 있습니다\nHierarchy 또는 Project에서 Avatar를 위 영역으로 드래그하세요",
            _ =>
                "队列为空\n将 Avatar 从 Hierarchy 或 Project 拖入上方区域"
        };

        public static string BadgeUploading(int current, int total) => _lang switch {
            AppLanguage.Japanese => $"{current} / {total} 番目をアップロード中",
            AppLanguage.English  => $"Uploading {current} of {total}",
            AppLanguage.Korean   => $"{total}개 중 {current}번째 업로드 중",
            _                    => $"正在上传第 {current} / {total} 个"
        };

        public static string BadgeSummary(int total, int success, int failed) => _lang switch {
            AppLanguage.Japanese => $"合計 {total}   成功 {success}   失敗 {failed}",
            AppLanguage.English  => $"Total {total}   Done {success}   Failed {failed}",
            AppLanguage.Korean   => $"전체 {total}   성공 {success}   실패 {failed}",
            _                    => $"共 {total} 个   {success} 成功   {failed} 失败"
        };

        public static string LblUrgent => _lang switch {
            AppLanguage.Japanese => "[優先]",
            AppLanguage.English  => "[Urgent]",
            AppLanguage.Korean   => "[긴급]",
            _                    => "[紧急]"
        };

        public static string LblNoBlueprintId => _lang switch {
            AppLanguage.Japanese => "⚠ Blueprint ID なし",
            AppLanguage.English  => "⚠ No Blueprint ID",
            AppLanguage.Korean   => "⚠ Blueprint ID 없음",
            _                    => "⚠ 无 Blueprint ID"
        };

        public static string TipMarkUrgent => _lang switch {
            AppLanguage.Japanese => "優先キューに挿入",
            AppLanguage.English  => "Prioritize",
            AppLanguage.Korean   => "우선 처리",
            _                    => "插队优先"
        };

        public static string TipCancelUrgent => _lang switch {
            AppLanguage.Japanese => "優先をキャンセル",
            AppLanguage.English  => "Remove Priority",
            AppLanguage.Korean   => "우선 해제",
            _                    => "取消紧急"
        };

        public static string TipCancelItem => _lang switch {
            AppLanguage.Japanese => "キャンセル",
            AppLanguage.English  => "Cancel",
            AppLanguage.Korean   => "취소",
            _                    => "取消"
        };

        public static string TipRemoveItem => _lang switch {
            AppLanguage.Japanese => "削除",
            AppLanguage.English  => "Remove",
            AppLanguage.Korean   => "제거",
            _                    => "移除"
        };

        // ── Status labels ─────────────────────────────────────────────────────
        public static string StatusPending => _lang switch {
            AppLanguage.Japanese => "待機中",
            AppLanguage.English  => "Pending",
            AppLanguage.Korean   => "대기 중",
            _                    => "待上传"
        };

        public static string StatusBuilding => _lang switch {
            AppLanguage.Japanese => "ビルド中…",
            AppLanguage.English  => "Building…",
            AppLanguage.Korean   => "빌드 중…",
            _                    => "编译中…"
        };

        public static string StatusUploading => _lang switch {
            AppLanguage.Japanese => "アップロード中…",
            AppLanguage.English  => "Uploading…",
            AppLanguage.Korean   => "업로드 중…",
            _                    => "上传中…"
        };

        public static string StatusSuccess => _lang switch {
            AppLanguage.Japanese => "✓ 完了",
            AppLanguage.English  => "✓ Done",
            AppLanguage.Korean   => "✓ 완료",
            _                    => "✓ 完成"
        };

        public static string StatusFailed(int retries, int max) => _lang switch {
            AppLanguage.Japanese => $"✗ 失敗 ({retries}/{max})",
            AppLanguage.English  => $"✗ Failed ({retries}/{max})",
            AppLanguage.Korean   => $"✗ 실패 ({retries}/{max})",
            _                    => $"✗ 失败 ({retries}/{max})"
        };

        public static string StatusSkipped => _lang switch {
            AppLanguage.Japanese => "スキップ済み",
            AppLanguage.English  => "Skipped",
            AppLanguage.Korean   => "건너뜀",
            _                    => "已跳过"
        };

        public static string StatusUnknown => _lang switch {
            AppLanguage.Japanese => "不明",
            AppLanguage.English  => "Unknown",
            AppLanguage.Korean   => "알 수 없음",
            _                    => "未知"
        };

        // ── Log tab ───────────────────────────────────────────────────────────
        public static string LogEntryCount(int count) => _lang switch {
            AppLanguage.Japanese => $"{count} 件",
            AppLanguage.English  => $"{count} entries",
            AppLanguage.Korean   => $"{count}건",
            _                    => $"共 {count} 条"
        };

        public static string LogNoEntries => _lang switch {
            AppLanguage.Japanese => "記録なし",
            AppLanguage.English  => "No entries yet",
            AppLanguage.Korean   => "기록 없음",
            _                    => "暂无记录"
        };

        public static string BtnExportTxt => _lang switch {
            AppLanguage.Japanese => "TXT 出力",
            AppLanguage.English  => "Export TXT",
            AppLanguage.Korean   => "TXT 내보내기",
            _                    => "导出 TXT"
        };

        public static string LogIdDuration(string id, float sec) => _lang switch {
            AppLanguage.Japanese => $"ID: {id}  所要時間: {sec:F1}s",
            AppLanguage.English  => $"ID: {id}  Duration: {sec:F1}s",
            AppLanguage.Korean   => $"ID: {id}  소요 시간: {sec:F1}초",
            _                    => $"ID: {id}  耗时: {sec:F1}s"
        };

        public static string LblElapsedTime(string formatted) => _lang switch {
            AppLanguage.Japanese => $"⏱ {formatted}",
            AppLanguage.English  => $"⏱ {formatted}",
            AppLanguage.Korean   => $"⏱ {formatted}",
            _                    => $"⏱ {formatted}"
        };

        // ── Inter-upload countdown ────────────────────────────────────────────

        public static string CountdownLabel(int sec) => _lang switch {
            AppLanguage.Japanese => $"次のアップロードまで  {sec} 秒",
            AppLanguage.English  => $"Next upload starts in  {sec}s",
            AppLanguage.Korean   => $"다음 업로드까지  {sec}초",
            _                    => $"下一个将在  {sec} 秒后开始"
        };

        public static string CountdownHint => _lang switch {
            AppLanguage.Japanese => "この間に順序変更・削除・追加が可能です",
            AppLanguage.English  => "You can reorder, remove or add items now",
            AppLanguage.Korean   => "지금 순서 변경, 삭제 또는 추가할 수 있습니다",
            _                    => "可以趁此时间调整顺序、删除或添加模型"
        };

        public static string BtnSkipCountdown => _lang switch {
            AppLanguage.Japanese => "今すぐ開始",
            AppLanguage.English  => "Start Now",
            AppLanguage.Korean   => "지금 시작",
            _                    => "立即开始"
        };

        // ── Settings tab ──────────────────────────────────────────────────────
        public static string SettingsLangTitle => _lang switch {
            AppLanguage.Japanese => "言語 / Language",
            AppLanguage.English  => "Language",
            AppLanguage.Korean   => "언어",
            _                    => "界面语言"
        };

        public static string SettingsUploadTitle => _lang switch {
            AppLanguage.Japanese => "アップロード設定",
            AppLanguage.English  => "Upload Settings",
            AppLanguage.Korean   => "업로드 설정",
            _                    => "上传设置"
        };

        public static string SettingsCountdownLabel => _lang switch {
            AppLanguage.Japanese => "アップロード間隔（秒）",
            AppLanguage.English  => "Inter-upload delay (seconds)",
            AppLanguage.Korean   => "업로드 간격 (초)",
            _                    => "每个模型上传间隔（秒）"
        };

        public static string SettingsAudioFeedback => _lang switch {
            AppLanguage.Japanese => "完了 / 失敗時に音を再生する",
            AppLanguage.English  => "Play audio feedback on finish / failure",
            AppLanguage.Korean   => "완료 / 실패 시 알림음 재생",
            _                    => "完成 / 失败时播放声音提示"
        };

        public static string SettingsRetryInfo => _lang switch {
            AppLanguage.Japanese =>
                $"失敗時は最大 {UploadQueueItem.MaxRetries} 回再試行、間隔 5 秒",
            AppLanguage.English =>
                $"On failure: up to {UploadQueueItem.MaxRetries} retries, 5 s apart",
            AppLanguage.Korean =>
                $"실패 시 최대 {UploadQueueItem.MaxRetries}회 재시도, 5초 간격",
            _ =>
                $"失败最多自动重试 {UploadQueueItem.MaxRetries} 次，每次间隔 5 秒"
        };

        public static string SettingsDataTitle => _lang switch {
            AppLanguage.Japanese => "データ管理",
            AppLanguage.English  => "Data Management",
            AppLanguage.Korean   => "데이터 관리",
            _                    => "数据管理"
        };

        public static string BtnClearPersistData => _lang switch {
            AppLanguage.Japanese => "保存済みキューデータをすべて削除",
            AppLanguage.English  => "Clear All Persisted Queue Data",
            AppLanguage.Korean   => "저장된 대기열 데이터 모두 삭제",
            _                    => "清除所有持久化队列数据"
        };

        public static string BtnExportUploadLog => _lang switch {
            AppLanguage.Japanese => "アップロードログを出力 (.txt)",
            AppLanguage.English  => "Export Upload Log (.txt)",
            AppLanguage.Korean   => "업로드 로그 내보내기 (.txt)",
            _                    => "导出上传日志 (.txt)"
        };

        public static string SettingsAboutTitle => _lang switch {
            AppLanguage.Japanese => "このツールについて",
            AppLanguage.English  => "About",
            AppLanguage.Korean   => "정보",
            _                    => "关于与支持"
        };

        public static string VersionDesc => _lang switch {
            AppLanguage.Japanese => "SDK 著作権自動同意対応 | Unity 2022.3 LTS+",
            AppLanguage.English  => "Auto-accept SDK copyright dialogs | Unity 2022.3 LTS+",
            AppLanguage.Korean   => "SDK 저작권 대화 자동 수락 | Unity 2022.3 LTS+",
            _                    => "支持 SDK 自动确认版权 | Unity 2022.3 LTS+"
        };

        public static string BtnGitHub => _lang switch {
            AppLanguage.Japanese => "🌐 プロジェクトページ (GitHub)",
            AppLanguage.English  => "🌐 Project Page (GitHub)",
            AppLanguage.Korean   => "🌐 프로젝트 페이지 (GitHub)",
            _                    => "🌐 项目主页 (GitHub)"
        };

        public static string BtnAuthor => _lang switch {
            AppLanguage.Japanese => "👤 作者: 逻辑XR",
            AppLanguage.English  => "👤 Author: 逻辑XR",
            AppLanguage.Korean   => "👤 개발자: 逻辑XR",
            _                    => "👤 作者: 逻辑XR"
        };

        public static string Disclaimer => _lang switch {
            AppLanguage.Japanese =>
                "【使用許諾と免責事項】\n\n" +
                "このプラグインは著作権ダイアログへの自動同意機能を内蔵しており、" +
                "完全自動アップロードを実現するためのものです。\n" +
                "• アップロードするモデル / 素材の著作権または正当なライセンスを必ず保有していること。\n" +
                "• 無断使用モデルのアップロードや規約違反による VRC アカウント停止・法的紛争について、" +
                "作者は一切の責任を負いません。\n" +
                "• 本プラグインを使用することで、上記条件および MIT ライセンスに完全同意したものとみなします。",
            AppLanguage.English =>
                "[Terms of Use & Disclaimer]\n\n" +
                "This plugin includes automatic acceptance of copyright dialogs to enable " +
                "fully automated unattended uploads.\n" +
                "• You must own full copyright or have a valid license for every model/asset you upload.\n" +
                "• The author accepts no liability for VRC account bans or legal disputes arising from " +
                "unauthorized uploads or policy violations.\n" +
                "• By using this plugin you fully accept the above terms and the MIT open-source license.",
            AppLanguage.Korean =>
                "【이용 약관 및 면책 조항】\n\n" +
                "이 플러그인은 완전 자동 업로드를 위해 저작권 대화 자동 수락 기능을 포함하고 있습니다.\n" +
                "• 업로드하는 모든 모델/에셋에 대한 완전한 저작권 또는 유효한 라이선스를 보유해야 합니다.\n" +
                "• 무단 업로드 또는 정책 위반으로 인한 VRC 계정 정지나 법적 분쟁에 대해 " +
                "개발자는 어떠한 책임도 지지 않습니다.\n" +
                "• 이 플러그인을 사용함으로써 위 약관 및 MIT 오픈소스 라이선스에 완전히 동의하는 것으로 간주됩니다.",
            _ =>
                "【使用协议与免责声明】\n\n" +
                "本插件内置自动同意版权弹窗功能，仅为实现全自动挂机上传。\n" +
                "• 使用者必须确保拥有所上传模型/素材的完全版权或合法授权。\n" +
                "• 因盗用模型、违规上传等导致的 VRC 账号封禁或法律纠纷，作者概不负责。\n" +
                "• 使用本插件即代表您完全理解并同意以上条款及 MIT 开源协议。"
        };

        // ── Dialogs ───────────────────────────────────────────────────────────
        public static string DialogClearTitle => _lang switch {
            AppLanguage.Japanese => "確認",
            AppLanguage.English  => "Confirm",
            AppLanguage.Korean   => "확인",
            _                    => "确认"
        };

        public static string DialogClearMsg => _lang switch {
            AppLanguage.Japanese => "保存済みのキューデータを削除しますか？",
            AppLanguage.English  => "Delete saved queue data?",
            AppLanguage.Korean   => "저장된 대기열 데이터를 삭제하시겠습니까?",
            _                    => "清除已保存的队列？"
        };

        public static string DialogOk => _lang switch {
            AppLanguage.Japanese => "確認",
            AppLanguage.English  => "OK",
            AppLanguage.Korean   => "확인",
            _                    => "确认"
        };

        public static string DialogCancel => _lang switch {
            AppLanguage.Japanese => "キャンセル",
            AppLanguage.English  => "Cancel",
            AppLanguage.Korean   => "취소",
            _                    => "取消"
        };

        public static string ExportLogTitle => _lang switch {
            AppLanguage.Japanese => "アップロードログを出力",
            AppLanguage.English  => "Export Upload Log",
            AppLanguage.Korean   => "업로드 로그 내보내기",
            _                    => "导出上传日志"
        };

        // ── Controller / log messages ─────────────────────────────────────────
        public static string LogUploadSuccess => _lang switch {
            AppLanguage.Japanese => "アップロード成功",
            AppLanguage.English  => "Upload succeeded",
            AppLanguage.Korean   => "업로드 성공",
            _                    => "上传成功"
        };

        public static string LogCancelled => _lang switch {
            AppLanguage.Japanese => "キャンセルされました",
            AppLanguage.English  => "Cancelled",
            AppLanguage.Korean   => "취소됨",
            _                    => "已取消"
        };

        public static string LogUserCancelled => _lang switch {
            AppLanguage.Japanese => "ユーザーが手動でキャンセルしました",
            AppLanguage.English  => "Cancelled by user",
            AppLanguage.Korean   => "사용자에 의해 취소됨",
            _                    => "用户手动取消"
        };

        public static string LogUserCancelledLabel => _lang switch {
            AppLanguage.Japanese => "ユーザーがキャンセル",
            AppLanguage.English  => "User cancelled",
            AppLanguage.Korean   => "사용자 취소",
            _                    => "用户取消"
        };

        public static string LogRetry(float delaySec, int current, int max, string err) => _lang switch {
            AppLanguage.Japanese =>
                $"失敗、{delaySec}s 後に再試行 ({current}/{max}): {err}",
            AppLanguage.English =>
                $"Failed, retrying in {delaySec}s ({current}/{max}): {err}",
            AppLanguage.Korean =>
                $"실패, {delaySec}초 후 재시도 ({current}/{max}): {err}",
            _ =>
                $"失败，{delaySec}s 后重试 ({current}/{max}): {err}"
        };

        public static string LogFinalFailed(string err) => _lang switch {
            AppLanguage.Japanese => $"最終的に失敗: {err}",
            AppLanguage.English  => $"Permanently failed: {err}",
            AppLanguage.Korean   => $"최종 실패: {err}",
            _                    => $"最终失败: {err}"
        };

        public static string LogQueueDone(int success, int failed) => _lang switch {
            AppLanguage.Japanese => $"キュー完了 — 成功: {success}、失敗: {failed}",
            AppLanguage.English  => $"Queue finished — Success: {success}, Failed: {failed}",
            AppLanguage.Korean   => $"대기열 완료 — 성공: {success}, 실패: {failed}",
            _                    => $"队列完成 — 成功: {success}，失败: {failed}"
        };

        public static string LogInterrupted => _lang switch {
            AppLanguage.Japanese => "エディター終了により中断",
            AppLanguage.English  => "Interrupted by editor close",
            AppLanguage.Korean   => "에디터 종료로 인해 중단됨",
            _                    => "编辑器关闭中断"
        };

        // ── Automator error strings ───────────────────────────────────────────
        public static string ErrNoBuilder => _lang switch {
            AppLanguage.Japanese =>
                "VRChat Avatar Builder を取得できませんでした。\n" +
                "VRChat SDK > Show Control Panel を開いてログインしてください。",
            AppLanguage.English =>
                "Could not obtain VRChat Avatar Builder.\n" +
                "Please open VRChat SDK > Show Control Panel and sign in first.",
            AppLanguage.Korean =>
                "VRChat Avatar Builder를 가져올 수 없습니다.\n" +
                "VRChat SDK > Show Control Panel을 열고 로그인해 주세요.",
            _ =>
                "无法获取 VRChat Avatar Builder。\n" +
                "请先通过 VRChat SDK > Show Control Panel 打开面板并登录。"
        };

        public static string ErrNoAvatarInScene => _lang switch {
            AppLanguage.Japanese =>
                "シーン内に Avatar が見つかりません。シーンが読み込まれており、階層パスが正しいか確認してください。",
            AppLanguage.English =>
                "Avatar not found in scene. Ensure the scene is loaded and the hierarchy path is correct.",
            AppLanguage.Korean =>
                "씬에서 Avatar를 찾을 수 없습니다. 씬이 로드되어 있고 계층 경로가 올바른지 확인하세요.",
            _ =>
                "无法在场景中找到该 Avatar。请确认场景已加载且对象层级路径正确。"
        };

        public static string ErrInstantiateFailed => _lang switch {
            AppLanguage.Japanese => "GameObject のインスタンス化に失敗しました。",
            AppLanguage.English  => "Failed to instantiate GameObject.",
            AppLanguage.Korean   => "GameObject 인스턴스화에 실패했습니다.",
            _                    => "GameObject 实例化失败。"
        };

        public static string ErrNoDescriptor => _lang switch {
            AppLanguage.Japanese =>
                "対象 GameObject に VRCAvatarDescriptor コンポーネントが見つかりません。",
            AppLanguage.English =>
                "VRCAvatarDescriptor component not found on target GameObject.",
            AppLanguage.Korean =>
                "대상 GameObject에서 VRCAvatarDescriptor 컴포넌트를 찾을 수 없습니다.",
            _ =>
                "目标 GameObject 上未找到 VRCAvatarDescriptor 组件。"
        };

        public static string ErrCancelledMsg => _lang switch {
            AppLanguage.Japanese => "キャンセルされました",
            AppLanguage.English  => "Cancelled",
            AppLanguage.Korean   => "취소됨",
            _                    => "已取消"
        };

        public static string ErrCopyrightFailed => _lang switch {
            AppLanguage.Japanese => "著作権ダイアログの自動スキップに失敗しました。",
            AppLanguage.English  => "Failed to auto-dismiss copyright dialog.",
            AppLanguage.Korean   => "저작권 대화 자동 건너뛰기에 실패했습니다.",
            _                    => "版权声明自动跳过失败。"
        };

        public static string ErrUploadPrefix => _lang switch {
            AppLanguage.Japanese => "アップロード失敗: ",
            AppLanguage.English  => "Upload failed: ",
            AppLanguage.Korean   => "업로드 실패: ",
            _                    => "上传失败: "
        };

        public static string ErrBuildBlocked => _lang switch {
            AppLanguage.Japanese => "ビルドがブロックされました: ",
            AppLanguage.English  => "Build blocked: ",
            AppLanguage.Korean   => "빌드 차단됨: ",
            _                    => "构建被拦截: "
        };

        public static string ErrValidation => _lang switch {
            AppLanguage.Japanese => "バリデーション失敗: ",
            AppLanguage.English  => "Validation failed: ",
            AppLanguage.Korean   => "검증 실패: ",
            _                    => "合规拦截: "
        };

        public static string ErrSystem => _lang switch {
            AppLanguage.Japanese => "システムエラー: ",
            AppLanguage.English  => "System error: ",
            AppLanguage.Korean   => "시스템 오류: ",
            _                    => "系统异常: "
        };

        public static string ErrNoAvatarInController => _lang switch {
            AppLanguage.Japanese =>
                "シーン内に Avatar GameObject が見つかりません。シーンが読み込まれており、階層パスが正しいか確認してください。",
            AppLanguage.English =>
                "Avatar GameObject not found in scene. Ensure scene is loaded and hierarchy path is correct.",
            AppLanguage.Korean =>
                "씬에서 Avatar GameObject를 찾을 수 없습니다. 씬이 로드되어 있고 계층 경로가 올바른지 확인하세요.",
            _ =>
                "无法在场景中找到该 Avatar GameObject。请确保场景已加载且层级路径正确。"
        };

        public static string ErrUploadFailed => _lang switch {
            AppLanguage.Japanese => "アップロード失敗",
            AppLanguage.English  => "Upload failed",
            AppLanguage.Korean   => "업로드 실패",
            _                    => "上传失败"
        };

        public static string AutoAcceptLog(string btnText) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] VRC ポップアップを自動確認しました：[{btnText}]",
            AppLanguage.English =>
                $"[VRCBatchUploader] Auto-confirmed VRC dialog: [{btnText}]",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] VRC 대화 자동 확인: [{btnText}]",
            _ =>
                $"[VRCBatchUploader] 自动确认了 VRC 弹窗拦截：[{btnText}]"
        };

        public static string UploadSuccessLog(string name) => _lang switch {
            AppLanguage.Japanese =>
                $"<color=green><b>[VRCBatchUploader] アップロード成功: {name}</b></color>",
            AppLanguage.English =>
                $"<color=green><b>[VRCBatchUploader] Upload succeeded: {name}</b></color>",
            AppLanguage.Korean =>
                $"<color=green><b>[VRCBatchUploader] 업로드 성공: {name}</b></color>",
            _ =>
                $"<color=green><b>[VRCBatchUploader] 上传成功: {name}</b></color>"
        };

        // ── Window scan/add log messages ──────────────────────────────────────
        public static string LogSkipNoDescriptor(string goName) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] {goName} をスキップ: VRCAvatarDescriptor がありません",
            AppLanguage.English =>
                $"[VRCBatchUploader] Skipped {goName}: no VRCAvatarDescriptor",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] {goName} 건너뜀: VRCAvatarDescriptor 없음",
            _ =>
                $"[VRCBatchUploader] 跳过 {goName}：没有 VRCAvatarDescriptor"
        };

        public static string LogSkipAlreadyInQueue(string goName) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] {goName} はすでにキューにあります、スキップ",
            AppLanguage.English =>
                $"[VRCBatchUploader] {goName} already in queue, skipping",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] {goName} 이미 대기열에 있음, 건너뜀",
            _ =>
                $"[VRCBatchUploader] {goName} 已在队列中，跳过"
        };

        public static string LogScanDone(int count) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] スキャン完了、{count} 個追加（非アクティブ含む）",
            AppLanguage.English =>
                $"[VRCBatchUploader] Scan complete, added {count} avatar(s) (including inactive)",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] 스캔 완료, {count}개 추가됨 (비활성 포함)",
            _ =>
                $"[VRCBatchUploader] 扫描完成，新增 {count} 个（含未激活）"
        };

        public static string LogUploadSuccessController(string name) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] ✓ {name} のアップロードが完了しました",
            AppLanguage.English =>
                $"[VRCBatchUploader] ✓ {name} upload complete",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] ✓ {name} 업로드 완료",
            _ =>
                $"[VRCBatchUploader] ✓ {name} 上传完成"
        };

        public static string LogUploadFailedController(string name, int retries, int max, string err) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] ✗ {name} アップロード失敗 ({retries}/{max}): {err}",
            AppLanguage.English =>
                $"[VRCBatchUploader] ✗ {name} upload failed ({retries}/{max}): {err}",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] ✗ {name} 업로드 실패 ({retries}/{max}): {err}",
            _ =>
                $"[VRCBatchUploader] ✗ {name} 上传失败 ({retries}/{max}): {err}"
        };

        // ── Feature: Duplicate Blueprint ID ───────────────────────────────────

        public static string ErrDuplicateBlueprintTitle => _lang switch {
            AppLanguage.Japanese => "Blueprint ID の重複が検出されました",
            AppLanguage.English  => "Duplicate Blueprint IDs Detected",
            AppLanguage.Korean   => "중복 Blueprint ID 감지됨",
            _                    => "检测到重复的 Blueprint ID"
        };

        public static string ErrDuplicateBlueprintMsg(string ids) => _lang switch {
            AppLanguage.Japanese =>
                $"以下の Blueprint ID がキュー内で重複しています。\n" +
                $"同じモデルを複数回アップロードするとデータが上書きされ、意図しない結果になる可能性があります。\n\n" +
                $"重複 ID:\n{ids}\n\n" +
                $"重複を解消してから再度アップロードしてください。",
            AppLanguage.English =>
                $"The following Blueprint IDs appear more than once in the queue.\n" +
                $"Uploading the same avatar twice may overwrite data unexpectedly.\n\n" +
                $"Duplicate IDs:\n{ids}\n\n" +
                $"Please remove the duplicates before starting.",
            AppLanguage.Korean =>
                $"다음 Blueprint ID가 대기열에서 중복됩니다.\n" +
                $"같은 아바타를 두 번 업로드하면 데이터가 예기치 않게 덮어쓰일 수 있습니다.\n\n" +
                $"중복 ID:\n{ids}\n\n" +
                $"시작하기 전에 중복을 제거해 주세요.",
            _ =>
                $"以下 Blueprint ID 在队列中出现了多次。\n" +
                $"重复上传同一模型可能导致数据意外覆盖。\n\n" +
                $"重复 ID:\n{ids}\n\n" +
                $"请先移除重复项再开始上传。"
        };

        public static string LblDuplicateIdWarning => _lang switch {
            AppLanguage.Japanese => "⚠ Blueprint ID 重複",
            AppLanguage.English  => "⚠ Duplicate Blueprint ID",
            AppLanguage.Korean   => "⚠ Blueprint ID 중복",
            _                    => "⚠ Blueprint ID 重复"
        };

        // ── Feature: No Blueprint ID warning ──────────────────────────────────

        public static string WarnNoBlueprintTitle => _lang switch {
            AppLanguage.Japanese => "新しいアバターの作成",
            AppLanguage.English  => "Create New Avatars",
            AppLanguage.Korean   => "새 아바타 만들기",
            _                    => "创建新模型"
        };

        public static string WarnNoBlueprintMsg(string names) => _lang switch {
            AppLanguage.Japanese => $"以下は新しい非公開アバターとして作成されます。\n\n{names}\n\nアップロードに必要な権利を持っていることを確認するものとし、VRChat の著作権確認には自動で同意します。",
            AppLanguage.English  => $"These will be created as new private avatars:\n\n{names}\n\nVRChat's copyright agreement is accepted for you, which certifies that you have the rights to upload them.",
            AppLanguage.Korean   => $"다음은 새 비공개 아바타로 만들어집니다.\n\n{names}\n\n업로드할 권리가 있음을 확인하는 VRChat 저작권 동의가 자동으로 수락됩니다.",
            _                    => $"以下模型将创建为新的私有模型：\n\n{names}\n\n工具会自动同意 VRChat 的版权确认，即您确认拥有上传这些模型的权利。"
        };

        public static string BtnCreateNewAvatars => _lang switch {
            AppLanguage.Japanese => "作成してアップロード",
            AppLanguage.English  => "Create & Upload",
            AppLanguage.Korean   => "만들고 업로드",
            _                    => "创建并上传"
        };

        public static string WarnNoBlueprintSkipBtn => _lang switch {
            AppLanguage.Japanese => "スキップして続行",
            AppLanguage.English  => "Skip & Continue",
            AppLanguage.Korean   => "건너뛰고 계속",
            _                    => "跳过并继续"
        };

        public static string LblFirstUploadHint => _lang switch {
            AppLanguage.Japanese => "初回アップロード — 非公開で作成",
            AppLanguage.English  => "First upload — will be created as private",
            AppLanguage.Korean   => "첫 업로드 — 비공개로 생성",
            _                    => "首次上传 — 将创建为私有"
        };

        public static string LblAvatarName => _lang switch {
            AppLanguage.Japanese => "名前",
            AppLanguage.English  => "Name",
            AppLanguage.Korean   => "이름",
            _                    => "名称"
        };

        public static string ErrNoName => _lang switch {
            AppLanguage.Japanese => "新しいアバターには名前が必要です。",
            AppLanguage.English  => "New avatars need a name.",
            AppLanguage.Korean   => "새 아바타에는 이름이 필요합니다.",
            _                    => "新模型需要填写名称。"
        };

        // ── Feature: Multi platform uploads ─────────────────────────────────────
        public static string LblSwitchingPlatform(string platform) => _lang switch {
            AppLanguage.Japanese => $"{platform} に切り替え中です。完了後に自動で続行します。",
            AppLanguage.English  => $"Switching to {platform}. The queue carries on by itself afterwards.",
            AppLanguage.Korean   => $"{platform}(으)로 전환 중입니다. 완료되면 자동으로 계속됩니다.",
            _                    => $"正在切换到 {platform}，完成后会自动继续。"
        };

        public static string LogSkipPlatformVersion(string name, string mainAvatar) => _lang switch {
            AppLanguage.Japanese => $"[VRCBatchUploader] スキップ {name}: {mainAvatar} と一緒にアップロードされます",
            AppLanguage.English  => $"[VRCBatchUploader] Skipped {name}: it is uploaded together with {mainAvatar}",
            AppLanguage.Korean   => $"[VRCBatchUploader] 건너뜀 {name}: {mainAvatar}와(과) 함께 업로드됩니다",
            _                    => $"[VRCBatchUploader] 跳过 {name}：会随 {mainAvatar} 一起上传"
        };

        public static string ErrSwitchFailed(string platform) => _lang switch {
            AppLanguage.Japanese => $"{platform} に切り替えられませんでした。Console のスクリプトエラーと Unity Hub の対応モジュールを確認してください。",
            AppLanguage.English  => $"Could not switch to {platform}. Check the Console for script errors, and that its module is installed in Unity Hub.",
            AppLanguage.Korean   => $"{platform}(으)로 전환하지 못했습니다. Console의 스크립트 오류와 Unity Hub의 모듈을 확인하세요.",
            _                    => $"无法切换到 {platform}，请检查 Console 中的脚本错误，以及 Unity Hub 中是否安装了对应模块。"
        };

        public static string ErrNotLoggedIn => _lang switch {
            AppLanguage.Japanese => "[VRCBatchUploader] SDK パネルでログインしてから「再開」を押してください。",
            AppLanguage.English  => "[VRCBatchUploader] Not logged in. Log in on the SDK panel, then press Resume.",
            AppLanguage.Korean   => "[VRCBatchUploader] SDK 패널에서 로그인한 다음 재개를 누르세요.",
            _                    => "[VRCBatchUploader] 尚未登录，请在 SDK 面板登录后点击继续。"
        };

        // ── Feature: Session Summary ───────────────────────────────────────────

        public static string SessionSummaryBannerTitle => _lang switch {
            AppLanguage.Japanese => "✅ アップロード完了",
            AppLanguage.English  => "✅ Upload Session Complete",
            AppLanguage.Korean   => "✅ 업로드 세션 완료",
            _                    => "✅ 上传会话完成"
        };

        public static string SessionSummaryBody(int success, int failed, int skipped,
                                                 string duration, string start, string end) => _lang switch {
            AppLanguage.Japanese =>
                $"成功: {success}  失敗: {failed}  スキップ: {skipped}　|　" +
                $"所要時間: {duration}　({start} → {end})",
            AppLanguage.English =>
                $"Success: {success}  Failed: {failed}  Skipped: {skipped}  |  " +
                $"Duration: {duration}  ({start} → {end})",
            AppLanguage.Korean =>
                $"성공: {success}  실패: {failed}  건너뜀: {skipped}  |  " +
                $"소요 시간: {duration}  ({start} → {end})",
            _ =>
                $"成功: {success}  失败: {failed}  跳过: {skipped}　|　" +
                $"总耗时: {duration}　({start} → {end})"
        };

        public static string BtnDismiss => _lang switch {
            AppLanguage.Japanese => "閉じる",
            AppLanguage.English  => "Dismiss",
            AppLanguage.Korean   => "닫기",
            _                    => "关闭"
        };

        // ── Feature: Auto-Description Versioning ──────────────────────────────

        public static string SettingsDescSuffixTitle => _lang switch {
            AppLanguage.Japanese => "自動バージョン記述（Description 追記）",
            AppLanguage.English  => "Auto-Description Versioning",
            AppLanguage.Korean   => "자동 설명 버전 관리 (Description 접미사)",
            _                    => "自动版本号追加 (Description 后缀)"
        };

        public static string SettingsDescSuffixLabel => _lang switch {
            AppLanguage.Japanese => "追記するテキスト",
            AppLanguage.English  => "Append to description",
            AppLanguage.Korean   => "설명에 추가할 텍스트",
            _                    => "追加到描述末尾"
        };

        public static string SettingsDescSuffixHint => _lang switch {
            AppLanguage.Japanese =>
                "入力した文字列がアップロード前に各モデルの Description 末尾に自動で追記されます。\n" +
                "例: \" | v1.2 Update 2026-03-26\"\n" +
                "空白の場合は何も追記しません。",
            AppLanguage.English =>
                "This text will be appended to each avatar's Description before uploading.\n" +
                "Example: \" | v1.2 Update 2026-03-26\"\n" +
                "Leave blank to append nothing.",
            AppLanguage.Korean =>
                "업로드 전 각 아바타의 Description 끝에 이 텍스트가 자동으로 추가됩니다.\n" +
                "예시: \" | v1.2 Update 2026-03-26\"\n" +
                "비워두면 아무것도 추가하지 않습니다.",
            _ =>
                "上传前会自动将此文本追加到每个模型 Description 的末尾。\n" +
                "示例：\" | v1.2 Update 2026-03-26\"\n" +
                "留空则不做任何追加。"
        };

        public static string LogDescSuffixApplied(string name, string suffix) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] {name}: Description に追記しました → \"{suffix}\"",
            AppLanguage.English =>
                $"[VRCBatchUploader] {name}: appended description suffix → \"{suffix}\"",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] {name}: Description 접미사 추가됨 → \"{suffix}\"",
            _ =>
                $"[VRCBatchUploader] {name}: 已追加描述后缀 → \"{suffix}\""
        };

        // ══════════════════════════════════════════════════════════════════════
        // v1.6.0 — New Feature Strings
        // ══════════════════════════════════════════════════════════════════════

        // ── Feature: Sort by Hierarchy ──────────────────────────────────────

        public static string BtnSortHierarchy => _lang switch {
            AppLanguage.Japanese => "階層で並替",
            AppLanguage.English  => "Sort by Hierarchy",
            AppLanguage.Korean   => "계층 순 정렬",
            _                    => "按层级排序"
        };

        public static string LogSortedByHierarchy => _lang switch {
            AppLanguage.Japanese => "[VRCBatchUploader] キューを Hierarchy 順に並べ替えました",
            AppLanguage.English  => "[VRCBatchUploader] Queue sorted by hierarchy order",
            AppLanguage.Korean   => "[VRCBatchUploader] 대기열이 계층 순서로 정렬되었습니다",
            _                    => "[VRCBatchUploader] 队列已按 Hierarchy 层级排序"
        };

        // ── Feature: Auto-disable on success ────────────────────────────────

        public static string SettingsAutoDisableOnSuccess => _lang switch {
            AppLanguage.Japanese => "アップロード成功後にシーンオブジェクトを自動非表示",
            AppLanguage.English  => "Auto-disable scene object on success",
            AppLanguage.Korean   => "업로드 성공 후 씬 오브젝트 자동 비활성화",
            _                    => "上传成功后自动隐藏场景对象"
        };

        public static string SettingsAutoDisableHint => _lang switch {
            AppLanguage.Japanese =>
                "有効にすると、アップロード成功したモデルのシーン内 GameObject が自動で非アクティブになります。\n" +
                "失敗したモデルはアクティブのまま残るため、視覚的にすぐ区別できます。",
            AppLanguage.English =>
                "When enabled, the scene GameObject of a successfully uploaded avatar is automatically deactivated.\n" +
                "Failed avatars remain active, making it easy to see which ones need attention.",
            AppLanguage.Korean =>
                "활성화하면 업로드 성공한 아바타의 씬 내 GameObject가 자동으로 비활성화됩니다.\n" +
                "실패한 아바타는 활성 상태로 남아 어떤 것이 주의가 필요한지 쉽게 구분할 수 있습니다.",
            _ =>
                "开启后，上传成功的模型对应的场景 GameObject 将自动设为未激活。\n" +
                "失败的模型保持激活状态，一目了然。"
        };

        public static string LogAutoDisabled(string name) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] {name}: アップロード成功 → シーンオブジェクトを非表示にしました",
            AppLanguage.English =>
                $"[VRCBatchUploader] {name}: upload success → scene object deactivated",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] {name}: 업로드 성공 → 씬 오브젝트 비활성화됨",
            _ =>
                $"[VRCBatchUploader] {name}: 上传成功 → 已自动隐藏场景对象"
        };

        // ── Feature: Fetch Online Avatar Data ───────────────────────────────

        public static string LblOnline => "[Online]";

        public static string LogFetchingOnlineData(string id) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] オンラインデータを取得中: {id}",
            AppLanguage.English =>
                $"[VRCBatchUploader] Fetching online data: {id}",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] 온라인 데이터 가져오는 중: {id}",
            _ =>
                $"[VRCBatchUploader] 正在拉取线上数据: {id}"
        };

        public static string LogOnlineDataFetched(string id, string name) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] オンラインデータ取得成功: {id} → \"{name}\"",
            AppLanguage.English =>
                $"[VRCBatchUploader] Online data fetched: {id} → \"{name}\"",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] 온라인 데이터 가져오기 성공: {id} → \"{name}\"",
            _ =>
                $"[VRCBatchUploader] 线上数据拉取成功: {id} → \"{name}\""
        };

        public static string LogOnlineDataFailed(string id) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] オンラインデータの取得に失敗: {id}（ローカル名を使用します）",
            AppLanguage.English =>
                $"[VRCBatchUploader] Failed to fetch online data: {id} (using local name)",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] 온라인 데이터 가져오기 실패: {id} (로컬 이름 사용)",
            _ =>
                $"[VRCBatchUploader] 线上数据拉取失败: {id}（将使用本地名称）"
        };

        // ── Feature: Detach Blueprint ID ────────────────────────────────────

        public static string BtnDetachAllDuplicates => _lang switch {
            AppLanguage.Japanese => "重複 ID を一括クリア",
            AppLanguage.English  => "Detach All Duplicates",
            AppLanguage.Korean   => "중복 ID 일괄 제거",
            _                    => "一键剥离所有重复 ID"
        };

        public static string BtnDetachId => _lang switch {
            AppLanguage.Japanese => "ID 解除",
            AppLanguage.English  => "Detach",
            AppLanguage.Korean   => "ID 제거",
            _                    => "清除 ID"
        };

        public static string TipDetachId => _lang switch {
            AppLanguage.Japanese => "Blueprint ID をクリアして新規アバターとしてアップロード",
            AppLanguage.English  => "Clear Blueprint ID to upload as a new avatar",
            AppLanguage.Korean   => "Blueprint ID를 제거하여 새 아바타로 업로드",
            _                    => "清除蓝图 ID，作为新模型上传"
        };

        public static string LogDetachedId(string name) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] {name}: Blueprint ID をクリアしました（新規アバターとしてアップロード）",
            AppLanguage.English =>
                $"[VRCBatchUploader] {name}: Blueprint ID detached (will upload as new avatar)",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] {name}: Blueprint ID 제거됨 (새 아바타로 업로드됩니다)",
            _ =>
                $"[VRCBatchUploader] {name}: 已剥离 Blueprint ID（将作为新模型上传）"
        };

        public static string LogDetachedAllDuplicates(int count) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] {count} 件の重複 Blueprint ID をクリアしました",
            AppLanguage.English =>
                $"[VRCBatchUploader] Detached Blueprint ID from {count} duplicate item(s)",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] {count}개 중복 항목의 Blueprint ID가 제거되었습니다",
            _ =>
                $"[VRCBatchUploader] 已剥离 {count} 个重复项的 Blueprint ID"
        };

        // ── Feature: Missing Script Pre-check ───────────────────────────────

        public static string ErrMissingScript => _lang switch {
            AppLanguage.Japanese =>
                "Missing Script を検出、自動スキップ",
            AppLanguage.English =>
                "Missing Script detected, auto-skipped",
            AppLanguage.Korean =>
                "Missing Script 감지됨, 자동 건너뜀",
            _ =>
                "检测到 Missing Script，已拦截"
        };

        public static string LogMissingScriptSkipped(string name) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] {name}: Missing Script を検出、スキップしました",
            AppLanguage.English =>
                $"[VRCBatchUploader] {name}: Missing Script detected, skipped",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] {name}: Missing Script 감지됨, 건너뜀",
            _ =>
                $"[VRCBatchUploader] {name}: 检测到 Missing Script，已自动跳过"
        };

        public static string LogPreCheckResults(int passed, int failed) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] 事前チェック完了: {passed} 件合格、{failed} 件スキップ（Missing Script）",
            AppLanguage.English =>
                $"[VRCBatchUploader] Pre-check complete: {passed} passed, {failed} skipped (Missing Script)",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] 사전 검사 완료: {passed}개 통과, {failed}개 건너뜀 (Missing Script)",
            _ =>
                $"[VRCBatchUploader] 预检完成: {passed} 个通过，{failed} 个跳过（Missing Script）"
        };

        // ── Feature: Copy Error & Ping Object ───────────────────────────────

        public static string TipCopyError => _lang switch {
            AppLanguage.Japanese => "エラーをクリップボードにコピー",
            AppLanguage.English  => "Copy error to clipboard",
            AppLanguage.Korean   => "오류를 클립보드에 복사",
            _                    => "复制错误信息"
        };

        public static string TipPingObject => _lang switch {
            AppLanguage.Japanese => "Hierarchy 内のオブジェクトを選択",
            AppLanguage.English  => "Ping object in Hierarchy",
            AppLanguage.Korean   => "Hierarchy에서 오브젝트 선택",
            _                    => "在层级中定位对象"
        };

        // ── Feature: Webhook Push Notification ──────────────────────────────

        public static string SettingsWebhookTitle => _lang switch {
            AppLanguage.Japanese => "Webhook プッシュ通知",
            AppLanguage.English  => "Webhook Push Notification",
            AppLanguage.Korean   => "Webhook 푸시 알림",
            _                    => "Webhook 推送通知"
        };

        public static string SettingsWebhookUrlLabel => _lang switch {
            AppLanguage.Japanese => "Webhook URL",
            AppLanguage.English  => "Webhook URL",
            AppLanguage.Korean   => "Webhook URL",
            _                    => "Webhook URL"
        };

        public static string SettingsWebhookHint => _lang switch {
            AppLanguage.Japanese =>
                "Discord Webhook URL またはFeishu / Lark / Slack の Incoming Webhook URL を入力。\n" +
                "キュー完了時に自動で結果を通知します。空白の場合は何も送信しません。",
            AppLanguage.English =>
                "Enter a Discord, Feishu / Lark, or Slack Incoming Webhook URL.\n" +
                "A summary will be sent when the queue finishes. Leave blank to disable.",
            AppLanguage.Korean =>
                "Discord, Feishu / Lark 또는 Slack Incoming Webhook URL을 입력하세요.\n" +
                "대기열 완료 시 자동으로 결과를 알립니다. 비워두면 전송하지 않습니다.",
            _ =>
                "填入 Discord / 飞书 / Slack 的 Incoming Webhook URL。\n" +
                "队列完成后自动推送结果摘要。留空则不发送。"
        };

        public static string BtnTestWebhook => _lang switch {
            AppLanguage.Japanese => "テスト送信",
            AppLanguage.English  => "Test",
            AppLanguage.Korean   => "테스트",
            _                    => "测试"
        };

        public static string WebhookTestMsg => _lang switch {
            AppLanguage.Japanese => "🔔 VRC Batch Uploader: Webhook テスト送信成功！",
            AppLanguage.English  => "🔔 VRC Batch Uploader: Webhook test successful!",
            AppLanguage.Korean   => "🔔 VRC Batch Uploader: Webhook 테스트 성공!",
            _                    => "🔔 VRC Batch Uploader: Webhook 测试成功！"
        };

        public static string WebhookFinishMsg(int success, int failed, int skipped, string duration) => _lang switch {
            AppLanguage.Japanese =>
                $"✅ VRC バッチアップロード完了！\n成功: {success}　失敗: {failed}　スキップ: {skipped}\n所要時間: {duration}",
            AppLanguage.English =>
                $"✅ VRC Batch Upload Complete!\nSuccess: {success}  Failed: {failed}  Skipped: {skipped}\nDuration: {duration}",
            AppLanguage.Korean =>
                $"✅ VRC 일괄 업로드 완료!\n성공: {success}  실패: {failed}  건너뜀: {skipped}\n소요 시간: {duration}",
            _ =>
                $"✅ VRC 批量上传完成！\n成功: {success}　失败: {failed}　跳过: {skipped}\n总耗时: {duration}"
        };

        public static string LogWebhookSent => _lang switch {
            AppLanguage.Japanese => "[VRCBatchUploader] Webhook 通知を送信しました",
            AppLanguage.English  => "[VRCBatchUploader] Webhook notification sent",
            AppLanguage.Korean   => "[VRCBatchUploader] Webhook 알림 전송됨",
            _                    => "[VRCBatchUploader] Webhook 通知已发送"
        };

        public static string LogWebhookFailed(string err) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] Webhook 送信失敗: {err}",
            AppLanguage.English =>
                $"[VRCBatchUploader] Webhook send failed: {err}",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] Webhook 전송 실패: {err}",
            _ =>
                $"[VRCBatchUploader] Webhook 发送失败: {err}"
        };

        public static string LogWebhookTestOk => _lang switch {
            AppLanguage.Japanese => "[VRCBatchUploader] Webhook テスト送信に成功しました",
            AppLanguage.English  => "[VRCBatchUploader] Webhook test sent successfully",
            AppLanguage.Korean   => "[VRCBatchUploader] Webhook 테스트 전송 성공",
            _                    => "[VRCBatchUploader] Webhook 测试发送成功"
        };

        public static string LogWebhookTestFailed(string err) => _lang switch {
            AppLanguage.Japanese =>
                $"[VRCBatchUploader] Webhook テスト失敗: {err}",
            AppLanguage.English =>
                $"[VRCBatchUploader] Webhook test failed: {err}",
            AppLanguage.Korean =>
                $"[VRCBatchUploader] Webhook 테스트 실패: {err}",
            _ =>
                $"[VRCBatchUploader] Webhook 测试失败: {err}"
        };

        // ══════════════════════════════════════════════════════════════════════
        // v1.7.0 — Multiplatform, Live Status, Search & SDK Quick-Open Strings
        // ══════════════════════════════════════════════════════════════════════

        public static string BtnCheckLive => _lang switch {
            AppLanguage.Japanese => "公開確認",
            AppLanguage.English  => "Check Live",
            AppLanguage.Korean   => "배포 확인",
            _                    => "检查线上"
        };

        public static string BtnCheckingLive => _lang switch {
            AppLanguage.Japanese => "確認中...",
            AppLanguage.English  => "Checking...",
            AppLanguage.Korean   => "확인 중...",
            _                    => "检查中..."
        };

        public static string TipCheckLive => _lang switch {
            AppLanguage.Japanese => "VRChat API に問い合わせて、各アバターで公開中のプラットフォーム（Win/Quest）を確認します",
            AppLanguage.English  => "Query VRChat API to show which platforms (Win/Quest) are currently live for each avatar",
            AppLanguage.Korean   => "VRChat API에 조회하여 각 아바타의 현재 배포된 플랫폼(Win/Quest)을 표시합니다",
            _                    => "查询 VRChat API，显示每个模型当前已发布的平台（Win/Quest）"
        };

        public static string LblSearch => _lang switch {
            AppLanguage.Japanese => "検索:",
            AppLanguage.English  => "Search:",
            AppLanguage.Korean   => "검색:",
            _                    => "搜索:"
        };

        public static string FilterAll => _lang switch {
            AppLanguage.Japanese => "すべて",
            AppLanguage.English  => "All",
            AppLanguage.Korean   => "전체",
            _                    => "全部"
        };

        public static string FilterChanged => _lang switch {
            AppLanguage.Japanese => "変更あり",
            AppLanguage.English  => "Changed",
            AppLanguage.Korean   => "변경됨",
            _                    => "有更改"
        };

        public static string FilterMulti => _lang switch {
            AppLanguage.Japanese => "マルチ",
            AppLanguage.English  => "Multi",
            AppLanguage.Korean   => "멀티",
            _                    => "多平台"
        };

        public static string FilterFailed => _lang switch {
            AppLanguage.Japanese => "失敗",
            AppLanguage.English  => "Failed",
            AppLanguage.Korean   => "실패",
            _                    => "失败"
        };

        public static string LblShowingCount(int shown, int total) => _lang switch {
            AppLanguage.Japanese => $"表示中: {shown} / {total}",
            AppLanguage.English  => $"Showing {shown} / {total}",
            AppLanguage.Korean   => $"표시 중: {shown} / {total}",
            _                    => $"当前显示 {shown} / {total}"
        };

        public static string LblNoSearchMatches => _lang switch {
            AppLanguage.Japanese => "検索・フィルター条件に一致するアバターがありません。",
            AppLanguage.English  => "No avatars match the current search/filter.",
            AppLanguage.Korean   => "현재 검색/필터 조건에 일치하는 아바타가 없습니다.",
            _                    => "没有符合当前搜索或筛选条件的模型。"
        };

        public static string TipUploadSingle(string name) => _lang switch {
            AppLanguage.Japanese => $"{name} のみアップロード",
            AppLanguage.English  => $"Upload just {name}",
            AppLanguage.Korean   => $"{name}만 업로드",
            _                    => $"仅上传 {name}"
        };

        public static string TipUploadSinglePlatforms(string name, string platforms) => _lang switch {
            AppLanguage.Japanese => $"{name} のみアップロード ({platforms})",
            AppLanguage.English  => $"Upload just {name} ({platforms})",
            AppLanguage.Korean   => $"{name}만 업로드 ({platforms})",
            _                    => $"仅上传 {name} ({platforms})"
        };

        public static string TipOpenInSdk(string name) => _lang switch {
            AppLanguage.Japanese => $"VRChat SDK Builder で {name} を開く",
            AppLanguage.English  => $"Open {name} in VRChat SDK Builder",
            AppLanguage.Korean   => $"VRChat SDK Builder에서 {name} 열기",
            _                    => $"在 VRChat SDK Builder 中打开 {name}"
        };

        public static string PlatformStateUploading => _lang switch {
            AppLanguage.Japanese => "アップロード中",
            AppLanguage.English  => "Uploading now",
            AppLanguage.Korean   => "업로드 중",
            _                    => "正在上传"
        };

        public static string PlatformStateFailed => _lang switch {
            AppLanguage.Japanese => "失敗 — クリックでこのプラットフォームのみ再試行",
            AppLanguage.English  => "Failed — click to retry just this platform",
            AppLanguage.Korean   => "실패 — 클릭하여 이 플랫폼만 재시도",
            _                    => "失败 — 点击仅重试此平台"
        };

        public static string PlatformStateUpToDate => _lang switch {
            AppLanguage.Japanese => "ローカル最新 — クリックでこのプラットフォームのみ再アップロード",
            AppLanguage.English  => "Up to date locally — click to re-upload just this platform",
            AppLanguage.Korean   => "로컬 최신 — 클릭하여 이 플랫폼만 다시 업로드",
            _                    => "本地最新 — 点击仅重新上传此平台"
        };

        public static string PlatformStatePending => _lang switch {
            AppLanguage.Japanese => "変更あり / 待機中 — クリックでこのプラットフォームのみアップロード",
            AppLanguage.English  => "Changed / Pending — click to upload just this platform",
            AppLanguage.Korean   => "변경됨 / 대기 중 — 클릭하여 이 플랫폼만 업로드",
            _                    => "有更改 / 待上传 — 点击仅上传此平台"
        };

        public static string LblLivePlatforms(string platforms) => _lang switch {
            AppLanguage.Japanese => $"公開中: {platforms}",
            AppLanguage.English  => $"Live: {platforms}",
            AppLanguage.Korean   => $"배포됨: {platforms}",
            _                    => $"线上: {platforms}"
        };

        public static string LblLiveNone => _lang switch {
            AppLanguage.Japanese => "公開中: なし",
            AppLanguage.English  => "Live: none",
            AppLanguage.Korean   => "배포됨: 없음",
            _                    => "线上: 无"
        };

        public static string TipLiveAll => _lang switch {
            AppLanguage.Japanese => "設定済みの全プラットフォームが VRChat に公開されています",
            AppLanguage.English  => "All configured platforms are live on VRChat",
            AppLanguage.Korean   => "설정된 모든 플랫폼이 VRChat에 배포되어 있습니다",
            _                    => "所有配置的平台均已在 VRChat 上线"
        };

        public static string TipLivePartial => _lang switch {
            AppLanguage.Japanese => "一部のプラットフォームがまだ VRChat に公開されていません",
            AppLanguage.English  => "Some configured platforms are not live on VRChat yet",
            AppLanguage.Korean   => "일부 플랫폼이 아직 VRChat에 배포되지 않았습니다",
            _                    => "部分配置的平台尚未在 VRChat 上线"
        };

        public static string TipRefreshLive => _lang switch {
            AppLanguage.Japanese => "VRChat から公開中プラットフォームを再取得",
            AppLanguage.English  => "Refresh live platforms from VRChat",
            AppLanguage.Korean   => "VRChat에서 배포된 플랫폼 새로고침",
            _                    => "从 VRChat 刷新线上已发布平台"
        };

        public static string ConfirmCreateSingleAvatar(string name) => _lang switch {
            AppLanguage.Japanese => $"「{name}」を新しいアバターとして作成してアップロードしますか？",
            AppLanguage.English  => $"Create and upload a new avatar for \"{name}\"?",
            AppLanguage.Korean   => $"\"{name}\"을(를) 새 아바타로 만들어 업로드하시겠습니까?",
            _                    => $"确定要为“{name}”创建并上传新模型吗？"
        };

        // ── Worlds support (v1.8.0) ───────────────────────────────────────────
        public static string BtnScanWorlds => _lang switch {
            AppLanguage.Japanese => "ワールド検索",
            AppLanguage.English  => "Scan Worlds",
            AppLanguage.Korean   => "월드 스캔",
            _                    => "扫描世界"
        };

        public static string DropZoneWorldsIdle => _lang switch {
            AppLanguage.Japanese => "Project からワールドシーン (.unity) をドラッグ＆ドロップ、または「ワールド検索」をクリック",
            AppLanguage.English  => "Drop World Scene (.unity) assets here, or click \"Scan Worlds\"",
            AppLanguage.Korean   => "Project에서 월드 씬(.unity)을 드래그하거나 \"월드 스캔\"을 클릭하세요",
            _                    => "拖入世界场景 (.unity) 资源到此处，或点击“扫描世界”"
        };

        public static string DropZoneWorldsReady => _lang switch {
            AppLanguage.Japanese => "ドロップしてワールドをキューに追加",
            AppLanguage.English  => "Release to add World(s) to queue",
            AppLanguage.Korean   => "놓아서 월드를 대기열에 추가",
            _                    => "松开以将世界添加到上传队列"
        };

        public static string SettingsWorldPlatformsTitle => _lang switch {
            AppLanguage.Japanese => "ワールドのアップロード対象プラットフォーム",
            AppLanguage.English  => "World Target Platforms",
            AppLanguage.Korean   => "월드 업로드 대상 플랫폼",
            _                    => "世界目标平台"
        };

        public static string SettingsWorldPC => _lang switch {
            AppLanguage.Japanese => "Windows (PC)",
            AppLanguage.English  => "Windows (PC)",
            AppLanguage.Korean   => "Windows (PC)",
            _                    => "Windows (PC)"
        };

        public static string SettingsWorldQuest => _lang switch {
            AppLanguage.Japanese => "Android (Quest)",
            AppLanguage.English  => "Android (Quest)",
            AppLanguage.Korean   => "Android (Quest)",
            _                    => "Android (Quest)"
        };

        public static string LogScanWorldsDone(int n) => _lang switch {
            AppLanguage.Japanese => $"[VRCBatchUploader] ワールド検索完了: {n} 件のシーンを追加しました",
            AppLanguage.English  => $"[VRCBatchUploader] World scan complete: added {n} world scene(s)",
            AppLanguage.Korean   => $"[VRCBatchUploader] 월드 스캔 완료: {n}개 씬 추가됨",
            _                    => $"[VRCBatchUploader] 世界扫描完成：新增 {n} 个世界场景"
        };

        // ── Public / private (v1.9.0) ────────────────────────────────────────
        public static string BtnVisibility => _lang switch {
            AppLanguage.Japanese => "公開設定",
            AppLanguage.English  => "Visibility",
            AppLanguage.Korean   => "공개 설정",
            _                    => "可见性"
        };

        public static string BtnVisibilityBusy => _lang switch {
            AppLanguage.Japanese => "変更中…",
            AppLanguage.English  => "Changing…",
            AppLanguage.Korean   => "변경 중…",
            _                    => "更改中…"
        };

        public static string TipVisibilityMenu => _lang switch {
            AppLanguage.Japanese => "表示中（検索／フィルター適用後）のアバターをまとめて公開／非公開にします",
            AppLanguage.English  => "Make every avatar currently shown (after search / filter) public or private",
            AppLanguage.Korean   => "현재 표시된(검색/필터 적용 후) 아바타를 일괄 공개/비공개로 전환",
            _                    => "将当前显示（搜索/筛选后）的所有模型设为公开或私有"
        };

        public static string MenuMakeShownPublic => _lang switch {
            AppLanguage.Japanese => "表示中のアバターをすべて公開",
            AppLanguage.English  => "Make shown avatars Public",
            AppLanguage.Korean   => "표시된 아바타 모두 공개",
            _                    => "将显示的模型全部设为公开"
        };

        public static string MenuMakeShownPrivate => _lang switch {
            AppLanguage.Japanese => "表示中のアバターをすべて非公開",
            AppLanguage.English  => "Make shown avatars Private",
            AppLanguage.Korean   => "표시된 아바타 모두 비공개",
            _                    => "将显示的模型全部设为私有"
        };

        public static string LblPublic => _lang switch {
            AppLanguage.Japanese => "公開",
            AppLanguage.English  => "Public",
            AppLanguage.Korean   => "공개",
            _                    => "公开"
        };

        public static string LblPrivate => _lang switch {
            AppLanguage.Japanese => "非公開",
            AppLanguage.English  => "Private",
            AppLanguage.Korean   => "비공개",
            _                    => "私有"
        };

        public static string LblVisibilityChanging => _lang switch {
            AppLanguage.Japanese => "変更中…",
            AppLanguage.English  => "Changing…",
            AppLanguage.Korean   => "변경 중…",
            _                    => "更改中…"
        };

        public static string TipMakePublic => _lang switch {
            AppLanguage.Japanese => "非公開です — クリックで公開に切り替え",
            AppLanguage.English  => "Private — click to make Public",
            AppLanguage.Korean   => "비공개 — 클릭하여 공개로 전환",
            _                    => "私有 — 点击设为公开"
        };

        public static string TipMakePrivate => _lang switch {
            AppLanguage.Japanese => "公開中です — クリックで非公開に切り替え",
            AppLanguage.English  => "Public — click to make Private",
            AppLanguage.Korean   => "공개 — 클릭하여 비공개로 전환",
            _                    => "公开 — 点击设为私有"
        };

        public static string TipVisibilityWorld => _lang switch {
            AppLanguage.Japanese => "ワールドの公開は VRChat SDK の「Community Labs に公開」から行ってください",
            AppLanguage.English  => "Worlds go public via Publish to Community Labs in the VRChat SDK",
            AppLanguage.Korean   => "월드 공개는 VRChat SDK의 Community Labs 게시로 진행하세요",
            _                    => "世界需通过 VRChat SDK 的“发布到 Community Labs”公开"
        };

        public static string BtnMakePublic => _lang switch {
            AppLanguage.Japanese => "公開にする",
            AppLanguage.English  => "Make Public",
            AppLanguage.Korean   => "공개로 전환",
            _                    => "设为公开"
        };

        public static string BtnMakePrivate => _lang switch {
            AppLanguage.Japanese => "非公開にする",
            AppLanguage.English  => "Make Private",
            AppLanguage.Korean   => "비공개로 전환",
            _                    => "设为私有"
        };

        public static string ErrNotLoggedInVisibility => _lang switch {
            AppLanguage.Japanese => "VRChat SDK にログインしてください",
            AppLanguage.English  => "Log in to the VRChat SDK first",
            AppLanguage.Korean   => "먼저 VRChat SDK에 로그인하세요",
            _                    => "请先登录 VRChat SDK"
        };

        public static string ErrCannotChangeVisibility => _lang switch {
            AppLanguage.Japanese => "この項目は現在公開設定を変更できません",
            AppLanguage.English  => "This item's visibility can't be changed right now",
            AppLanguage.Korean   => "지금은 이 항목의 공개 설정을 변경할 수 없습니다",
            _                    => "该项目当前无法更改可见性"
        };

        public static string NotifyVisibilityNothing => _lang switch {
            AppLanguage.Japanese => "変更が必要なアバターはありません",
            AppLanguage.English  => "No shown avatars need changing",
            AppLanguage.Korean   => "변경할 아바타가 없습니다",
            _                    => "没有需要更改的模型"
        };

        public static string ConfirmMakePublic(string name) => _lang switch {
            AppLanguage.Japanese => $"「{name}」を公開にしますか？\n誰でもクローンできるようになります。",
            AppLanguage.English  => $"Make \"{name}\" Public?\nAnyone will be able to clone it.",
            AppLanguage.Korean   => $"\"{name}\"을(를) 공개로 전환하시겠습니까?\n누구나 복제할 수 있게 됩니다.",
            _                    => $"确定将“{name}”设为公开吗？\n所有人都可以克隆它。"
        };

        public static string ConfirmBulkVisibility(int n, bool makePublic) => _lang switch {
            AppLanguage.Japanese => $"{n} 体のアバターを{(makePublic ? "公開" : "非公開")}にしますか？",
            AppLanguage.English  => $"Make {n} avatar(s) {(makePublic ? "Public" : "Private")}?",
            AppLanguage.Korean   => $"아바타 {n}개를 {(makePublic ? "공개" : "비공개")}로 전환하시겠습니까?",
            _                    => $"确定将 {n} 个模型设为{(makePublic ? "公开" : "私有")}吗？"
        };

        public static string NotifyVisibilityChanged(string name, string status) => _lang switch {
            AppLanguage.Japanese => $"{name}: {status}",
            AppLanguage.English  => $"{name} is now {status}",
            AppLanguage.Korean   => $"{name}: {status}",
            _                    => $"{name}：{status}"
        };

        public static string NotifyVisibilityFailed(string name, string err) => _lang switch {
            AppLanguage.Japanese => $"{name} の変更に失敗: {err}",
            AppLanguage.English  => $"Couldn't change {name}: {err}",
            AppLanguage.Korean   => $"{name} 변경 실패: {err}",
            _                    => $"{name} 更改失败：{err}"
        };

        public static string NotifyBulkVisibility(int changed, int failed, bool makePublic) => _lang switch {
            AppLanguage.Japanese => $"{changed} 体を{(makePublic ? "公開" : "非公開")}に変更（失敗 {failed}）",
            AppLanguage.English  => $"{changed} avatar(s) made {(makePublic ? "Public" : "Private")}, {failed} failed",
            AppLanguage.Korean   => $"{changed}개를 {(makePublic ? "공개" : "비공개")}로 전환 (실패 {failed})",
            _                    => $"已将 {changed} 个设为{(makePublic ? "公开" : "私有")}（失败 {failed}）"
        };

        public static string LogVisibilityChanged(string name, string status) => _lang switch {
            AppLanguage.Japanese => $"[VRCBatchUploader] 「{name}」の公開設定: {status}",
            AppLanguage.English  => $"[VRCBatchUploader] \"{name}\" is now {status}",
            AppLanguage.Korean   => $"[VRCBatchUploader] \"{name}\" 공개 설정: {status}",
            _                    => $"[VRCBatchUploader] “{name}”可见性：{status}"
        };

        public static string LogVisibilityFailed(string name, string wanted, string err) => _lang switch {
            AppLanguage.Japanese => $"[VRCBatchUploader] 「{name}」を {wanted} にできませんでした: {err}",
            AppLanguage.English  => $"[VRCBatchUploader] Couldn't make \"{name}\" {wanted}: {err}",
            AppLanguage.Korean   => $"[VRCBatchUploader] \"{name}\"을(를) {wanted}(으)로 전환 실패: {err}",
            _                    => $"[VRCBatchUploader] 无法将“{name}”设为 {wanted}：{err}"
        };
    }
}
