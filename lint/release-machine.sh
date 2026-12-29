# Sourced by the scripts that try out a release: a home of its own for dydo and dotnet, and what a refusal has to look like.

# The shell profiles to which `dydo init` could add its completion, of the person or runner whose machine this is.
profiles() {
  local home="${real_home:-}" file
  for file in "$home/.bashrc" "$home/.bash_profile" "$home/.bash_login" "$home/.zshrc" ${real_documents:+"$real_documents/PowerShell/Microsoft.PowerShell_profile.ps1"}; do
    if [ -e "$file" ]; then cksum "$file"; else echo "no $file"; fi
  done
}

# Puts the home, caches and settings of what runs from here into the folder $1. Windows programs ask Windows for the user's
# folders, not the environment, so there some files land in the real profile: that is for a runner which is thrown away.
own_home() {
  local native="$1"
  real_home="${HOME:-}"
  case "$(uname -s)" in
    MINGW* | MSYS* | CYGWIN*)
      if [ "${GITHUB_ACTIONS:-}" != true ]; then
        echo "$(basename "$0"): on Windows this writes to your own profile, so it runs only on a GitHub runner" >&2
        exit 1
      fi
      echo "$(basename "$0"): on this throwaway runner dydo may write to %LOCALAPPDATA%\\dydo and NuGet to %APPDATA%\\NuGet"
      real_home="$(cygpath -u "$USERPROFILE")" real_documents="$(cygpath -u -O)" native="$(cygpath -w "$1")"
      ;;
  esac
  profiles_before="$(profiles)"
  mkdir "$1/home"
  export HOME="$1/home" DOTNET_CLI_HOME="$native/home" NUGET_PACKAGES="$native/home/packages"
  export NUGET_HTTP_CACHE_PATH="$native/home/http" NUGET_PLUGINS_CACHE_PATH="$native/home/plugins"
  unset XDG_CONFIG_HOME XDG_DATA_HOME XDG_CACHE_HOME XDG_STATE_HOME CODEX_HOME
}

profiles_untouched() { [ "$(profiles)" = "$profiles_before" ]; }

# Whether stdin is exactly the one answer by which Claude Code and Codex refuse a call.
is_refusal() {
  jq -es 'length == 1 and (.[0] | type == "object" and keys == ["hookSpecificOutput"]) and (.[0].hookSpecificOutput |
    type == "object" and keys == ["hookEventName", "permissionDecision", "permissionDecisionReason"] and
    .hookEventName == "PreToolUse" and .permissionDecision == "deny" and
    (.permissionDecisionReason | type == "string" and test("\\S")))' >/dev/null 2>&1
}
