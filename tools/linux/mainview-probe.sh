#!/usr/bin/env bash
# 仅在专属 Xvfb 内测试原版主视图、Frame 导航和静态绑定。所有坐标均为 1024x640、100%。
set -euo pipefail
cd "$(dirname "$0")/../.."
export PROBE_LANGUAGE="${1:-zh-CN}"
case "$PROBE_LANGUAGE" in
    zh-CN) export EXPECTED='开始游戏' RUNNING='游戏正在运行' ;;
    en-US) export EXPECTED='Start Game' RUNNING='Game is Running' ;;
    *) echo "只接受 zh-CN 或 en-US" >&2; exit 2 ;;
esac
export PROBE_PAGE=MainView OUTPUT_DIR
OUTPUT_DIR=$(mktemp -d "$(git rev-parse --absolute-git-dir)/phase0/mainview.XXXXXX")
echo "验证输出 $OUTPUT_DIR"
bash tools/linux/dotnet-local.sh build src/Starward.GameInstall -c Release
bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release -p:HomeAudit=MainViewProbe
export WAYLAND_DISPLAY='' XDG_SESSION_TYPE=x11
xvfb-run -a -s '-screen 0 1024x640x24' bash -eu <<'RUN'
ulimit -c 0
log="$OUTPUT_DIR/window.log"
bash tools/linux/dotnet-local.sh tools/linux/UnoProbe/bin/Release/net11.0-desktop/UnoProbe.dll >"$log" 2>&1 &
pid=$!
finish() {
    if kill -0 "$pid" 2>/dev/null; then kill "$pid"; fi
    cat "$log"
}
trap finish EXIT

# 等事件而非只等进程。切回首个游戏时必须出现第二次绑定，不能误用首次日志。
wait_line() {
    local line=$1 count=${2:-1} attempt
    for attempt in {1..150}; do
        if ! kill -0 "$pid" 2>/dev/null; then break; fi
        if [[ $(grep -Fxc -- "$line" "$log") -ge $count ]]; then return; fi
        sleep 0.1
    done
    echo "未收到事件 ($count): $line" >&2
    exit 1
}
wait_line 'MainView probe loaded: passportUsers=1, icons=2'
wait_line "Launcher loaded: hkrpg_cn, button=$EXPECTED"
wait_line 'Offline play time: 12h 34m'
wait_line 'Banner probe loaded: banners=1, groups=1'
wait_line 'Offline: background opened'
xdotool search --onlyvisible --name 'Starward Linux.*MainView' getwindowgeometry

# Loaded 早于布局、解码和首帧。背景及公告需有图片细节，按钮区还需稳定两帧。
first="$OUTPUT_DIR/$PROBE_LANGUAGE.png"
previous=''
for frame in {1..30}; do
    sleep 0.4
    import -window root "$first"
    signature=$(magick "$first" -crop 180x44+804+556 -format '%#' info:)
    if [[ $signature == "$previous" && $(magick "$first" -crop 400x300+510+120 -format %k info:) -gt 1000 &&
          $(magick "$first" -crop 380x176+116+296 -format %k info:) -gt 5000 ]]; then
        break
    fi
    previous=$signature
    if [[ $frame == 30 ]]; then echo '主页图片或按钮未稳定绘制' >&2; exit 1; fi
done

click_at() {
    xdotool mousemove "$1" "$2" click 1 mousemove 512 210
}
click_at 240 380
wait_line 'Offline: banner tapped'
click_at 28 570
wait_line 'Offline: account opened'
sleep 0.4
import -window root "$OUTPUT_DIR/account.png"
click_at 96 560
wait_line 'Offline toggle: True'
click_at 512 210
wait_line 'Offline: account closed'
click_at 870 578
wait_line "Offline action: $RUNNING"
sleep 0.4
import -window root "$OUTPUT_DIR/running.png"
click_at 122 30
wait_line "Launcher loaded: hk4e_cn, button=$EXPECTED"
sleep 0.4
import -window root "$OUTPUT_DIR/switched.png"
click_at 82 30
wait_line "Launcher loaded: hkrpg_cn, button=$EXPECTED" 2
wait_line 'Banner probe loaded: banners=1, groups=1' 3
RUN
