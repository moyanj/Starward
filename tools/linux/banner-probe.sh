#!/usr/bin/env bash
# 原版公告 XAML 的离线展示探针；仅使用 Xvfb 和仓库私有 SDK/NuGet 缓存。
set -euo pipefail
cd "$(dirname "$0")/../.."
export PROBE_LANGUAGE="${1:-zh-CN}"
case "$PROBE_LANGUAGE" in
    zh-CN|en-US) ;;
    *) echo "只接受 zh-CN 或 en-US" >&2; exit 2 ;;
esac
export PROBE_PAGE=Banner OUTPUT_DIR
OUTPUT_DIR=$(mktemp -d "$(git rev-parse --absolute-git-dir)/phase0/banner.XXXXXX")
echo "验证输出 $OUTPUT_DIR"
bash tools/linux/dotnet-local.sh build src/Starward.GameInstall -c Release
bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release -p:HomeAudit=BannerProbe
export WAYLAND_DISPLAY='' XDG_SESSION_TYPE=x11
xvfb-run -a -s '-screen 0 1024x640x24' bash -eu <<'RUN'
ulimit -c 0
log="$OUTPUT_DIR/window.log"
bash tools/linux/dotnet-local.sh tools/linux/UnoProbe/bin/Release/net11.0-desktop/UnoProbe.dll >"$log" 2>&1 &
pid=$!
trap 'if kill -0 "$pid" 2>/dev/null; then kill "$pid"; fi' EXIT
for i in {1..45}; do
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    if grep -Fq 'Banner probe loaded: banners=2, groups=2' "$log"; then
        # FlipView 完成绑定不代表图片已解码。避免把首帧空白当作成功截图。
        for frame in {1..30}; do
            sleep 0.4
            import -window root "$OUTPUT_DIR/$PROBE_LANGUAGE.png"
            if [[ $(magick "$OUTPUT_DIR/$PROBE_LANGUAGE.png" -crop 380x176+322+168 -format %k info:) -gt 5000 ]]; then
                break
            fi
            if [[ $frame == 30 ]]; then echo '公告图片未绘制' >&2; exit 1; fi
        done
        magick "$OUTPUT_DIR/$PROBE_LANGUAGE.png" -crop 380x304+322+168 +repage "$OUTPUT_DIR/banner.png"
        for expected in \
            'Banner probe selection changed: selected=1' \
            'Banner probe image source changed: ms-appx:///Assets/Image/icon_zzz.jpg' \
            'Banner probe refresh applied: banners=1, groups=1' \
            'Banner probe empty content applied: banners=0, groups=0'; do
            for frame in {1..20}; do
                if grep -Fq "$expected" "$log"; then break; fi
                sleep 0.25
            done
            if ! grep -Fq "$expected" "$log"; then
                cat "$log" >&2
                echo "缺少动态横幅断言日志: $expected" >&2
                exit 1
            fi
        done
        cat "$log"
        exit 0
    fi
    sleep 1
done
cat "$log" >&2
echo '公告 XAML 未按时加载' >&2
exit 1
RUN
