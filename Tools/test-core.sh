#!/bin/bash
# Rules, fairness and progression tests. Needs only the .NET SDK, not Unity. About 20 seconds.
cd "$(dirname "$0")/CoreTests" && dotnet test -c Release --logger "console;verbosity=normal" 2>&1 | grep -E "error|^  Failed|Passed:|Failed:|Expected|But was|Total time"
