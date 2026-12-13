using System.Collections.Generic;

namespace StudioRaming.WarudoBatchBuilder
{
    // Texts of Select changed (Build tab), Size breakdown and the previous-output backups (History tab).
    public static partial class WbbLang
    {
        private static readonly Dictionary<string, string[]> BuildOutputTexts = new Dictionary<string, string[]>
        {
            {
                "Build.SelectChanged",
                new[]
                {
                    "변경된 프리팹만 선택",
                    "Select changed",
                    "変更されたものだけ選択"
                }
            },
            {
                "Build.SelectChangedTitle",
                new[]
                {
                    "변경된 프리팹 확인 중",
                    "Checking for changed prefabs",
                    "変更されたプレハブを確認中"
                }
            },
            {
                "Build.SelectChangedDone",
                new[]
                {
                    "변경된 프리팹 {0}개를 선택했습니다. 마지막 성공 빌드 이후 소스와 빌드 설정이 그대로여서 선택하지 않은 것: {1}개.",
                    "Selected {0} changed prefab(s). Left {1} with the same sources and build settings as their last successful build.",
                    "変更されたプレハブ {0} 件を選択しました。ソースとビルド設定が前回の成功ビルドから変わらず選択しなかったもの: {1} 件。"
                }
            },
            {
                "Build.SelectChangedNone",
                new[]
                {
                    "목록에 확인할 프리팹이 없습니다.",
                    "There are no listed prefabs to check.",
                    "確認するプレハブが一覧にありません。"
                }
            },
            {
                "Build.SelectChangedCanceled",
                new[]
                {
                    "확인을 취소했습니다. 선택은 그대로입니다.",
                    "Check canceled. The selection is unchanged.",
                    "確認をキャンセルしました。選択はそのままです。"
                }
            },
            {
                "History.SizeBreakdown",
                new[]
                {
                    "용량 구성 보기",
                    "Size breakdown",
                    "容量の内訳"
                }
            },
            {
                "History.SizeBreakdown.Title",
                new[]
                {
                    "용량 구성",
                    "Size breakdown",
                    "容量の内訳"
                }
            },
            {
                "History.SizeBreakdown.Header",
                new[]
                {
                    "프리팹이 쓰는 큰 에셋: {0}",
                    "Largest assets used by the prefab: {0}",
                    "プレハブが使う大きなアセット: {0}"
                }
            },
            {
                "History.SizeBreakdown.Note",
                new[]
                {
                    "소스 에셋의 Unity 메모리 크기로 계산한 추정치입니다. .warudo 파일 안의 압축된 크기와는 같지 않습니다.",
                    "An estimate from the size of the source assets in Unity. It does not equal the compressed size inside the .warudo file.",
                    "ソースアセットの Unity 上のサイズからの推定値です。.warudo ファイル内の圧縮後のサイズとは一致しません。"
                }
            },
            {
                "History.SizeBreakdown.Canceled",
                new[]
                {
                    "계산을 취소해서 일부만 보입니다.",
                    "The calculation was canceled, so only part of the assets are counted.",
                    "計算をキャンセルしたため、一部のみ表示しています。"
                }
            },
            {
                "History.SizeBreakdown.Empty",
                new[]
                {
                    "텍스처, 메시, 애니메이션, 오디오 에셋이 없습니다.",
                    "The prefab uses no texture, mesh, animation or audio assets.",
                    "テクスチャ・メッシュ・アニメーション・オーディオのアセットはありません。"
                }
            },
            {
                "History.SizeBreakdown.Total",
                new[]
                {
                    "에셋 {0}개, 합계 {1}. 큰 것부터 {2}개를 보여줍니다.",
                    "{0} assets, {1} in total. Showing the largest {2}.",
                    "アセット {0} 個、合計 {1}。大きい順に {2} 個を表示します。"
                }
            },
            {
                "History.SizeBreakdown.KindTexture",
                new[]
                {
                    "텍스처",
                    "Texture",
                    "テクスチャ"
                }
            },
            {
                "History.SizeBreakdown.KindMesh",
                new[]
                {
                    "메시",
                    "Mesh",
                    "メッシュ"
                }
            },
            {
                "History.SizeBreakdown.KindAnimation",
                new[]
                {
                    "애니메이션",
                    "Animation",
                    "アニメーション"
                }
            },
            {
                "History.SizeBreakdown.KindAudio",
                new[]
                {
                    "오디오",
                    "Audio",
                    "オーディオ"
                }
            },
            {
                "History.Backups.Summary",
                new[]
                {
                    "이전 출력 백업 {0}개 · {1}",
                    "Previous output backups: {0} · {1}",
                    "以前の出力バックアップ {0} 件 · {1}"
                }
            },
            {
                "History.Backups.SummaryUnknown",
                new[]
                {
                    "이전 출력 백업 {0}개 · {1} · 원본 위치를 모르는 것 {2}개",
                    "Previous output backups: {0} · {1} · {2} with unknown origin",
                    "以前の出力バックアップ {0} 件 · {1} · 元の場所が不明 {2} 件"
                }
            },
            {
                "History.Backups.None",
                new[]
                {
                    "이전 출력 백업이 없습니다.",
                    "No previous output backups.",
                    "以前の出力バックアップはありません。"
                }
            },
            {
                "History.Backups.Tip",
                new[]
                {
                    "빌드가 같은 이름의 .warudo 를 덮어쓰기 전에 Library 에 복사해 둔 이전 파일입니다. 빌드가 끝나면 지워지고, 실패하거나 중단되면 남을 수 있습니다.",
                    "Copies of a previous .warudo kept under Library before a build replaces the same name. They are removed when a build finishes and can stay behind after a failed or interrupted one.",
                    "ビルドが同名の .warudo を上書きする前に Library へ保管した以前のファイルです。ビルドが終わると削除され、失敗や中断のときは残ることがあります。"
                }
            },
            {
                "History.Backups.OpenFolder",
                new[]
                {
                    "백업 폴더 열기",
                    "Open folder",
                    "フォルダを開く"
                }
            },
            {
                "History.Backups.Restore",
                new[]
                {
                    "되돌리기",
                    "Restore",
                    "元に戻す"
                }
            },
            {
                "History.Backups.Restore.tip",
                new[]
                {
                    "이 백업을 원래 위치에 되돌려 놓습니다. 그 자리에 파일이 있으면 휴지통으로 보냅니다.",
                    "Put this backup back at its original path. A file already there goes to the Recycle Bin.",
                    "このバックアップを元の場所に戻します。そこにファイルがあればごみ箱へ移します。"
                }
            },
            {
                "History.Backups.RestoreNoOrigin.tip",
                new[]
                {
                    "원래 위치 기록이 없는 백업이라 되돌릴 수 없습니다. 폴더를 열어 직접 옮기세요.",
                    "This backup has no record of its original path, so it cannot be restored here. Open the folder and move it by hand.",
                    "元の場所の記録がないバックアップのため、ここからは戻せません。フォルダを開いて手動で移してください。"
                }
            },
            {
                "History.Backups.Cleanup",
                new[]
                {
                    "백업 정리",
                    "Clean up",
                    "バックアップを整理"
                }
            },
            {
                "History.Backups.Cleanup.tip",
                new[]
                {
                    "오래된 백업이나 전부를 휴지통으로 보냅니다. 먼저 확인창이 뜹니다.",
                    "Send old backups, or all of them, to the Recycle Bin. A confirmation comes first.",
                    "古いバックアップまたはすべてをごみ箱へ移します。先に確認ダイアログが出ます。"
                }
            },
            {
                "History.Backups.Busy.tip",
                new[]
                {
                    "빌드가 진행 중이거나 복구가 끝나지 않아 지금은 쓸 수 없습니다. (복구 대기 중이면 백업을 그대로 둡니다.)",
                    "Not available while a build runs or a recovery is pending.",
                    "ビルド中、または復旧が未完了のため、今は使えません。"
                }
            },
            {
                "History.Backups.Busy",
                new[]
                {
                    "빌드가 진행 중이거나 복구가 끝나지 않아 백업을 건드리지 않았습니다.",
                    "A build is running or a recovery is pending, so the backups were left alone.",
                    "ビルド中、または復旧が未完了のため、バックアップには触れませんでした。"
                }
            },
            {
                "History.Backups.RecoveryPending",
                new[]
                {
                    "이전 빌드의 복구가 아직 끝나지 않았습니다. 복구가 그 백업을 쓰므로 지금은 되돌리기와 정리를 하지 않았습니다.",
                    "A recovery from an earlier build is still pending and uses these backups, so Restore and Clean up were not run.",
                    "以前のビルドの復旧が未完了で、このバックアップを使うため、元に戻す・整理は実行しませんでした。"
                }
            },
            {
                "History.Backups.OriginUnknown",
                new[]
                {
                    "원본 위치 모름",
                    "origin unknown",
                    "元の場所は不明"
                }
            },
            {
                "History.Backups.RowTip",
                new[]
                {
                    "백업한 시각 {0}\n원래 위치 {1}\n백업 파일 {2}",
                    "Backed up {0}\nOriginal path {1}\nBackup file {2}",
                    "バックアップ日時 {0}\n元の場所 {1}\nバックアップファイル {2}"
                }
            },
            {
                "History.Backups.More",
                new[]
                {
                    "... 그 밖에 {0}개 (폴더를 열어 확인)",
                    "... and {0} more (open the folder)",
                    "... ほか {0} 件 (フォルダを開いて確認)"
                }
            },
            {
                "History.Backups.NoOrigin",
                new[]
                {
                    "이 백업에는 원래 위치 기록이 없습니다.",
                    "This backup has no record of its original path.",
                    "このバックアップには元の場所の記録がありません。"
                }
            },
            {
                "History.Backups.SizeMismatch",
                new[]
                {
                    "되돌린 파일의 크기가 백업과 다릅니다. 파일을 확인하세요.",
                    "The restored file has a different size than the backup. Check the file.",
                    "戻したファイルのサイズがバックアップと異なります。ファイルを確認してください。"
                }
            },
            {
                "History.Backups.RestoreConfirm",
                new[]
                {
                    "백업 {0} ({1}) 을 아래 위치에 되돌립니다.\n{2}",
                    "Put the backup {0} ({1}) back at:\n{2}",
                    "バックアップ {0} ({1}) を次の場所に戻します。\n{2}"
                }
            },
            {
                "History.Backups.RestoreReplace",
                new[]
                {
                    "그 위치에 이미 파일이 있습니다. 그 파일은 휴지통으로 보냅니다.",
                    "A file already exists there. It goes to the Recycle Bin.",
                    "その場所には既にファイルがあります。そのファイルはごみ箱へ移します。"
                }
            },
            {
                "History.Backups.Restored",
                new[]
                {
                    "백업을 되돌렸습니다: {0}. 백업 파일은 그대로 두었습니다.",
                    "Backup restored: {0}. The backup file was kept.",
                    "バックアップを戻しました: {0}。バックアップファイルはそのまま残しています。"
                }
            },
            {
                "History.Backups.RestoreFailed",
                new[]
                {
                    "백업을 되돌리지 못했습니다: {0}",
                    "Could not restore the backup: {0}",
                    "バックアップを戻せませんでした: {0}"
                }
            },
            {
                "History.Backups.CleanupTitle",
                new[]
                {
                    "이전 출력 백업 정리",
                    "Clean up previous output backups",
                    "以前の出力バックアップの整理"
                }
            },
            {
                "History.Backups.CleanupBody",
                new[]
                {
                    "백업 {0}개 ({1}) 가 있습니다. {2}일보다 오래된 것은 {3}개 ({4}) 입니다.\n정리한 파일은 휴지통으로 가며 영구 삭제하지 않습니다. 원본 위치를 모르는 백업이 이전 파일의 유일한 사본일 수 있으니 폴더를 먼저 확인하세요.",
                    "There are {0} backups ({1}). {3} of them ({4}) are older than {2} days.\nCleaned files go to the Recycle Bin and are never permanently deleted. A backup with an unknown origin may be the only copy of a previous file, so check the folder first.",
                    "バックアップが {0} 件 ({1}) あります。{2} 日より古いものは {3} 件 ({4}) です。\n整理したファイルはごみ箱へ移り、完全には削除されません。元の場所が不明なバックアップは以前のファイルの唯一のコピーかもしれないため、先にフォルダを確認してください。"
                }
            },
            {
                "History.Backups.CleanupOlder",
                new[]
                {
                    "{0}일 이전 것만",
                    "Older than {0} days",
                    "{0} 日より前のみ"
                }
            },
            {
                "History.Backups.CleanupAll",
                new[]
                {
                    "전부",
                    "All",
                    "すべて"
                }
            },
            {
                "History.Backups.CleanupDone",
                new[]
                {
                    "백업 {0}개를 휴지통으로 보냈습니다. 실패 {1}개.",
                    "Sent {0} backups to the Recycle Bin. {1} failed.",
                    "バックアップ {0} 件をごみ箱へ移しました。失敗 {1} 件。"
                }
            },
            {
                "History.Backups.CleanupNothing",
                new[]
                {
                    "정리할 백업이 없습니다.",
                    "No backups to clean up.",
                    "整理するバックアップはありません。"
                }
            },
        };
    }
}
