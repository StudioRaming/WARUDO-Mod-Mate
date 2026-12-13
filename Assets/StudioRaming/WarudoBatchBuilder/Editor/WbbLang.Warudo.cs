using System.Collections.Generic;

namespace StudioRaming.WarudoBatchBuilder
{
    public static partial class WbbLang
    {
        private static readonly Dictionary<string, string[]> WarudoTexts = new Dictionary<string, string[]>
        {
            {
                "Warudo.FolderLine",
                new[]
                {
                    "사용 중인 WARUDO: {0} ({1})",
                    "WARUDO in use: {0} ({1})",
                    "使用中の WARUDO: {0}（{1}）"
                }
            },
            {
                "Warudo.SourceOutput",
                new[]
                {
                    "출력 폴더 기준",
                    "from the output folder",
                    "出力フォルダから"
                }
            },
            {
                "Warudo.SourceSetting",
                new[]
                {
                    "WARUDO 폴더 설정",
                    "WARUDO folder setting",
                    "WARUDO フォルダ設定"
                }
            },
            {
                "Warudo.SourceSteam",
                new[]
                {
                    "Steam 자동 검색",
                    "found through Steam",
                    "Steam から自動検出"
                }
            },
            {
                "Warudo.FolderChange",
                new[]
                {
                    "WARUDO 선택",
                    "Choose WARUDO",
                    "WARUDO を選択"
                }
            },
            {
                "Warudo.FolderChange.tip",
                new[]
                {
                    "Steam 라이브러리에서 찾은 WARUDO 중 빌드에 쓸 것을 고릅니다. 이 프로젝트의 'WARUDO 폴더' 설정에 저장됩니다.",
                    "Pick which WARUDO found in the Steam libraries builds use. It is saved as this project's WARUDO folder setting.",
                    "Steam ライブラリで見つかった WARUDO のうち、ビルドで使うものを選びます。このプロジェクトの「WARUDO フォルダ」設定に保存されます。"
                }
            },
            {
                "Warudo.AutoSteam",
                new[]
                {
                    "자동 (Steam)",
                    "Automatic (Steam)",
                    "自動 (Steam)"
                }
            },
            {
                "Warudo.Leftover",
                new[]
                {
                    "남은 폴더, 설치 아님",
                    "leftover folder, not an install",
                    "残りフォルダ、インストールではありません"
                }
            },
            {
                "Warudo.LeftoverWarn",
                new[]
                {
                    "이 폴더에는 Warudo_Data/Managed 가 없습니다. WARUDO 를 다른 라이브러리로 옮기고 남은 폴더로, 이대로 빌드하면 어셈블리를 찾지 못해 실패합니다. [WARUDO 선택] 으로 실제 설치를 고르거나 [WARUDO 폴더 지정] 으로 설치 폴더를 지정하세요.",
                    "This folder has no Warudo_Data/Managed. It is what stays behind when WARUDO moves to another library, and builds fail with missing assemblies. Pick the real install with [Choose WARUDO], or point to it with [Set WARUDO folder].",
                    "このフォルダには Warudo_Data/Managed がありません。WARUDO を別のライブラリへ移した後に残ったフォルダで、このままビルドするとアセンブリが見つからず失敗します。[WARUDO を選択] で実際のインストールを選ぶか、[WARUDO フォルダを指定] で指定してください。"
                }
            },
        };
    }
}
