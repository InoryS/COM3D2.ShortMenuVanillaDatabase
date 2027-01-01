#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# Function: 下载 CM3D2.Toolkit 引用程序集 / Download the CM3D2.Toolkit reference assembly
"""下载 CM3D2.Toolkit.Guest4168Branch.dll 供 CI 编译使用。

CM3D2.Toolkit 没有发布到 NuGet，官方只在 GitHub Releases 提供 DLL：
https://github.com/JustAGuest4168/CM3D2.Toolkit/releases/tag/v1.0.3.0-dll
脚本固定 URL 并校验 SHA-256，下载到指定目录后由 `dotnet build -p:ToolkitDir=<dir>` 引用。

CM3D2.Toolkit is not published on NuGet; the official DLL is only available from GitHub
Releases. The URL is pinned and the file is verified against a fixed SHA-256 before use.
"""

import argparse
import hashlib
import os
import sys
import time
import urllib.request

TOOLKIT_VERSION = "v1.0.3.0-dll"
TOOLKIT_URL = (
    "https://github.com/JustAGuest4168/CM3D2.Toolkit/releases/download/"
    f"{TOOLKIT_VERSION}/CM3D2.Toolkit.Guest4168Branch.dll"
)
TOOLKIT_SHA256 = "b52da17137fdc014fc708bd7b82bd86649f33ffda940828a679e49d2017653ba"
FILE_NAME = "CM3D2.Toolkit.Guest4168Branch.dll"


def sha256_of(path):
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def download(url, dest, attempts=3):
    request = urllib.request.Request(url, headers={"User-Agent": "smvd-ci"})
    last_error = None
    for attempt in range(1, attempts + 1):
        try:
            with urllib.request.urlopen(request, timeout=60) as response, open(dest, "wb") as f:
                while True:
                    chunk = response.read(1 << 20)
                    if not chunk:
                        break
                    f.write(chunk)
            return
        except Exception as error:  # retry any network / HTTP error
            last_error = error
            print(f"download attempt {attempt}/{attempts} failed: {error}", file=sys.stderr)
            if attempt < attempts:
                time.sleep(2 * attempt)
    sys.exit(f"::error::failed to download {url}: {last_error}")


def main():
    parser = argparse.ArgumentParser(description="Fetch CM3D2.Toolkit.Guest4168Branch.dll")
    parser.add_argument("--output-dir", default="_deps", help="输出目录 / target directory")
    args = parser.parse_args()

    out_dir = os.path.abspath(args.output_dir)
    os.makedirs(out_dir, exist_ok=True)
    dest = os.path.join(out_dir, FILE_NAME)

    if os.path.isfile(dest) and sha256_of(dest) == TOOLKIT_SHA256:
        print(f"cached {dest} (sha256 ok)")
        return

    temporary = dest + ".download"
    download(TOOLKIT_URL, temporary)
    actual = sha256_of(temporary)
    if actual != TOOLKIT_SHA256:
        os.remove(temporary)
        sys.exit(f"::error::sha256 mismatch for {FILE_NAME}: expected {TOOLKIT_SHA256}, got {actual}")
    os.replace(temporary, dest)
    print(f"downloaded {dest} ({os.path.getsize(dest)} bytes, sha256 {actual})")


if __name__ == "__main__":
    main()
