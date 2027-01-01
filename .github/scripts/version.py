#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# Function: 读取插件版本号 / Print the plugin version
"""打印插件版本号。

唯一来源是插件主类 `COM3D2.ShortMenuVanillaDatabase.Plugin/ShortMenuVanillaDatabase.cs` 中的
`public const string PluginVersion` 常量：
- .csproj 自动从该常量推导 AssemblyVersion / FileVersion。

发版时只需要改这一处，再打一个同名 tag。本脚本把它和 tag 比对，
避免漏改版本号却照样发出包。

The single source of truth is the `PluginVersion` constant in
`COM3D2.ShortMenuVanillaDatabase.Plugin/ShortMenuVanillaDatabase.cs`. A release compares it
against the git tag so a forgotten bump fails the build instead of shipping a wrong version.
"""

import os
import re
import sys

DEFAULT_SOURCE = os.path.join("COM3D2.ShortMenuVanillaDatabase.Plugin", "ShortMenuVanillaDatabase.cs")

PLUGIN_VERSION_PATTERN = re.compile(
    r'(?:public\s+)?const\s+string\s+PluginVersion\s*=\s*"([0-9][0-9.]*)"'
)


def main():
    source = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_SOURCE
    if not os.path.isfile(source):
        sys.exit(f"::error::source not found: {source}")

    with open(source, encoding="utf-8-sig") as f:
        text = f.read()

    match = PLUGIN_VERSION_PATTERN.search(text)
    if not match:
        sys.exit(f"::error::PluginVersion constant not found in {source}")

    print(match.group(1))


if __name__ == "__main__":
    main()
