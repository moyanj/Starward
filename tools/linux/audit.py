"""从 Git 跟踪的源文件提取 Linux 移植复查点，不推断运行时支持。"""
from collections import Counter
from pathlib import Path
import re
import subprocess
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
RULES = {
    "Win32 / 原生调用": r"\b(?:Vanara\.PInvoke|LibraryImport|DllImport|NativeLibrary|Kernel32|User32|Shell32)\b",
    "注册表": r"\b(?:Registry|RegistryKey|RegistryHive)\b",
    "Windows App SDK / WinRT": r"\b(?:Microsoft\.Windows\.|Windows\.(?:ApplicationModel|Storage|System|Foundation|Graphics|Media|UI|Devices|Security)\.)",
    "WinUI": r"\bMicrosoft\.UI\.",
    "第三方 UI": r"\b(?:CommunityToolkit\.WinUI|Scighost\.WinUI|H\.NotifyIcon)\b",
    "图形及材质": r"\b(?:Win2D|ComputeSharp|AcrylicBrush|MicaBackdrop|ThemeShadow|AttachedDropShadow|Microsoft\.Graphics\.Canvas|DXGI)\b",
    "网页": r"\b(?:WebView2|CoreWebView2)\b",
    "进程与 IPC": r"\b(?:NamedPipe\w*|UseNamedPipes|ListenNamedPipe|ProcessStartInfo|GetProcessesByName|runas)\b",
    "安装与压缩": r"\b(?:SharpSevenZip\w*|CreateHardLink|DeviceIoControl|HPatch)\b",
}
FOCUS = {"App.xaml", "MainWindow.xaml", "GameLauncherPage.xaml", "StartGameButton.xaml", "GameBannerAndPost.xaml"}


def git(*args: str) -> str:
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True).strip()


def describe_xaml(content: str) -> str:
    # 使用展开后的命名空间，避免同一个控件在不同文件中使用不同前缀。
    root = ET.fromstring(content)
    custom = sorted({node.tag[7:].replace("}", ".") for node in root.iter()
                     if node.tag.startswith("{using:")})
    bindings = sum(value.count("{x:Bind") for node in root.iter() for value in node.attrib.values())
    return f"{bindings} | {', '.join(custom) or '无'}"


def main() -> None:
    paths = [Path(p) for p in git("ls-files", "src").splitlines()
             if p.endswith((".cs", ".xaml", ".csproj", ".cpp", ".vcxproj"))]
    rows: list[str] = []
    focus: list[str] = []
    counts: Counter[str] = Counter()
    for path in paths:
        content = (ROOT / path).read_text(encoding="utf-8-sig")
        if path.suffix == ".xaml":
            description = describe_xaml(content)
            if path.name in FOCUS:
                focus.append(f"| [{path.name}](../../{path}) | {description} |")
        # 每个文件每类只列首个命中点，避免高频引用淹没低频平台依赖。
        for label, pattern in RULES.items():
            match = re.search(pattern, content)
            if match:
                line = content.count("\n", 0, match.start()) + 1
                counts[label] += 1
                rows.append(f"| {label} | [{path}:{line}](../../{path}#L{line}) | `{match[0]}` |")
    if len(focus) != len(FOCUS):
        raise ValueError("首轮文件集发生变化，请复核测试范围")
    print("# Linux 平台依赖扫描\n")
    print(f"源码树 `{git('rev-parse', 'HEAD:src')}`。扫描 {len(paths)} 个文件，"
          f"其中 XAML {sum(p.suffix == '.xaml' for p in paths)} 个。\n")
    print("仅统计关键词命中的文件，包含注释和引用，分类可重叠。未命中也不能证明兼容。\n")
    print("## 首轮 XAML\n\n| 文件 | x:Bind 数 | 显式 using 控件 |\n|---|---:|---|")
    print(*focus, sep="\n")
    print("\n## 分类\n\n| 类型 | 文件 |\n|---|---:|")
    for label in RULES:
        print(f"| {label} | {counts[label]} |")
    print("\n## 首个匹配位置\n\n| 类型 | 文件 | 关键词 |\n|---|---|---|")
    print(*sorted(rows), sep="\n")


if __name__ == "__main__":
    main()
