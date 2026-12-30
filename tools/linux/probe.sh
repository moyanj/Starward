#!/usr/bin/env bash
# 单独的 Xvfb 会话确保截图不会包含用户桌面或游戏数据。
set -euo pipefail
cd "$(dirname "$0")/../.."
export PROBE_LANGUAGE="${1:-zh-CN}"
case "$PROBE_LANGUAGE" in
    zh-CN) export EXPECTED='开始游戏' RUNNING='游戏正在运行' ;;
    en-US) export EXPECTED='Start Game' RUNNING='Game is Running' ;;
    *) echo "只接受 zh-CN 或 en-US" >&2; exit 2 ;;
esac
export OUTPUT_DIR
OUTPUT_DIR=$(mktemp -d "$(git rev-parse --absolute-git-dir)/phase0/probe.XXXXXX")
echo "验证输出 $OUTPUT_DIR"
bash tools/linux/dotnet-local.sh build src/Starward.GameInstall -c Release
bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release
export WAYLAND_DISPLAY='' XDG_SESSION_TYPE=x11
xvfb-run -a -s '-screen 0 1024x640x24' bash -eu <<'RUN'
ulimit -c 0
log="$OUTPUT_DIR/window.log"
bash tools/linux/dotnet-local.sh tools/linux/UnoProbe/bin/Release/net11.0-desktop/UnoProbe.dll >"$log" 2>&1 &
pid=$!
trap 'if kill -0 "$pid" 2>/dev/null; then kill "$pid"; fi' EXIT
for i in {1..45}; do
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    if grep -Fq "StartGameButton loaded: $EXPECTED" "$log"; then
        # Loaded 可能早于首帧。两个按钮区域都画出内容后再开始点击。
        first="$OUTPUT_DIR/$PROBE_LANGUAGE.png"
        for frame in {1..30}; do
            sleep 0.5
            import -window root "$first"
            if [[ $(magick "$first" -crop 160x44+212+298 -format '%[fx:maxima>0]' info:) == 1 &&
                  $(magick "$first" -crop 180x44+422+298 -format '%[fx:maxima>0]' info:) == 1 ]]; then
                break
            fi
            if [[ $frame == 30 ]]; then
                echo "启动或预下载按钮未绘制" >&2
                exit 1
            fi
        done
        xdotool mousemove 292 320 click 1 mousemove 100 100
        sleep 1
        grep -Fq "Predownload: Running 42" "$log"
        xdotool mousemove 292 320
        sleep 1
        grep -Fxq "Predownload popup: Running" "$log"
        import -window root "$OUTPUT_DIR/pre-running.png"
        xdotool click 1 mousemove 100 100
        sleep 1
        grep -Fq "Predownload: Paused " "$log"
        import -window root "$OUTPUT_DIR/pre-paused.png"
        xdotool mousemove 292 320
        sleep 1
        import -window root "$OUTPUT_DIR/pre-resume.png"
        xdotool click 1 mousemove 100 100
        sleep 1
        [[ $(grep -Fc "Predownload: Running 42" "$log") == 2 ]]
        xdotool mousemove 490 320 click 1 mousemove 100 100
        sleep 1
        grep -Fxq "Game command: $RUNNING" "$log"
        xdotool mousemove 490 320
        sleep 1
        import -window root "$OUTPUT_DIR/running.png"
        grep -Fxq "Popup: GameIsRunning" "$log"
        xdotool mousemove 580 320 click 1 mousemove 100 100
        sleep 1
        grep -Fq "Settings command: 42 " "$log"
        import -window root "$OUTPUT_DIR/installing.png"
        xdotool mousemove 490 320
        sleep 1
        import -window root "$OUTPUT_DIR/popup.png"
        grep -Fxq "Popup: Installing" "$log"
        magick montage "$OUTPUT_DIR"/{"$PROBE_LANGUAGE",running,installing,popup}.png \
            -crop 320x200+352+155 -tile 2x -geometry +0+0 "$OUTPUT_DIR/states.png"
        magick montage "$OUTPUT_DIR"/{"$PROBE_LANGUAGE",pre-running,pre-paused,pre-resume}.png \
            -crop 252x210+166+150 -tile 2x -geometry +0+0 "$OUTPUT_DIR/predownload.png"
        cat "$log"
        exit 0
    fi
    sleep 1
done
cat "$log" >&2
echo "窗口退出或未按时加载预期资源" >&2
exit 1
RUN
