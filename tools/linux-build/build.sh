#!/bin/bash
# usage: build.sh <srcdir> <out.exe> [extra mcs args]
set -e
SRC=$1; OUT=$2; shift 2
REF=/usr/lib/mono/4.8-api; ST=/home/claude/stubs
mcs -nologo -sdk:4.8 -target:winexe -main:Program -optimize+ -codepage:65001 -win32icon:$SRC/assets/pointer.ico \
  -r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll -r:$REF/WindowsBase.dll \
  -r:$ST/UIAutomationClient.dll -r:$ST/UIAutomationTypes.dll -out:$OUT "$@" $SRC/src/*.cs
