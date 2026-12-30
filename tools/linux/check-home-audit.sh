#!/usr/bin/env bash
# 先检查每种模式实际引用的源码。最后两个对照只编译，不运行；意外成功也要复核。
set -euo pipefail
cd "$(dirname "$0")/../.."
dotnet=(bash tools/linux/dotnet-local.sh)
project=tools/linux/UnoProbe
out=$(mktemp -d "$(git rev-parse --absolute-git-dir)/phase0/audit-build.XXXXXX")
echo "诊断输出 $out"

for mode in '' BannerProbe MainViewProbe Banner Home; do
    items="$out/${mode:-Default}.json"
    "${dotnet[@]}" msbuild "$project" -nologo -p:Configuration=Release -p:HomeAudit="$mode" \
        -getItem:Compile,Page >"$items"
    # 不以项目文件中的 Remove 为准：Uno SDK 会在导入 targets 后补入默认 XAML。
    jq -e --arg mode "$mode" '
        .Items | (.Compile + .Page | map(.Filename + .Extension)) as $files |
        def hasfile($name): ($files | index($name)) != null;
        ($mode == "MainViewProbe") as $main |
        ($mode == "BannerProbe" or $main) as $offline |
        ($mode == "Banner" or $mode == "Home") as $original |
        (hasfile("BannerProbe.cs") == $offline) and
        (hasfile("MainViewProbe.cs") == $main) and
        (hasfile("LauncherProbe.cs") == $main) and
        (hasfile("PointerCursorProbe.cs") == $original) and
        (hasfile("PointerCursor.cs") == false) and
        (hasfile("NoAnimationImageExStyle.xaml") == $main) and
        (hasfile("GameBannerAndPost.xaml") == ($offline or $original)) and
        (hasfile("GameBannerAndPost.xaml.cs") == $original) and
        (hasfile("CachedImage.cs") == $original) and
        (hasfile("MainView.xaml") == ($main or $mode == "Home")) and
        (hasfile("GameLauncherPage.xaml") == ($main or $mode == "Home")) and
        (hasfile("MainView.xaml.cs") == ($mode == "Home")) and
        (hasfile("GameLauncherPage.xaml.cs") == ($mode == "Home")) and
        ($original or all(.Compile[] | select(.Identity | contains("/src/Starward/"));
            (.Filename | test("^(AppConfig|.*Service$)" ) | not) and
            ((.Filename | endswith(".xaml") | not) or .Filename == "StartGameButton.xaml" or .Filename == "PreDownloadButton.xaml")))
    ' "$items" >/dev/null || { echo "编译项不符合隔离约束：$items" >&2; exit 1; }
    echo "${mode:-Default}: 编译项检查通过"
done

# 与运行探针共享 obj 和 bin，须串行；先构建普通模式以还原依赖并排除工具链故障。
"${dotnet[@]}" build src/Starward.GameInstall -c Release
"${dotnet[@]}" build "$project" -c Release
for mode in Banner Home; do
    log="$out/$mode.log"
    if "${dotnet[@]}" build "$project" -c Release --no-restore -p:HomeAudit="$mode" >"$log" 2>&1; then
        echo "$mode 对照已能构建，请重新评估原版依赖" >&2
        exit 1
    fi
    if ! grep -Fq 'error UXAML0001: Unable to resolve ImageEx' "$log" ||
       grep -Eq 'error (CS0260|CS0101|CS0433|NETSDK1022)' "$log" ||
       { [[ $mode == Home ]] && ! grep -E 'MainView.xaml.*error UXAML0001: .*AppBackground' "$log" -q; }; then
        echo "$mode 的失败原因与已知基线不符，检查 $log" >&2
        exit 1
    fi
    echo "$mode: 已重现 ImageEx 及真实依赖错误（预期构建失败）"
done
