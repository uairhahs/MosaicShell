#!/usr/bin/env bash
# End-to-end check of mosaicist.sh against a tarball from build-tarball.sh, in a
# throwaway home with a space in its path, served as a local release. Nothing
# outside the throwaway folder is touched.
#
#   packaging/linux/test-install.sh TARBALL
#
# Checks: a fresh install (executables, menu entry, icons, command, no modules
# added by the installer, the Host running on its runtime), a repeat run that
# changes nothing, an update, a refused downgrade, a refused tampered download,
# a dev build that an older-dated release still replaces, and an uninstall that
# keeps settings.
set -euo pipefail

tarball="$(cd "$(dirname "${1:?usage: test-install.sh TARBALL}")" && pwd)/$(basename "$1")"
here="$(cd "$(dirname "$0")" && pwd)"
base_tag="$(basename "${tarball}")"
base_tag="${base_tag#MosaicShell-}"
base_tag="${base_tag%-linux-x86_64.tar.gz}"

work="$(mktemp -d)"
trap 'rm -rf "${work}"' EXIT
home="${work}/home dir"
rel="${work}/releases"
mkdir -p "${home}"

fail() {
	echo "FAIL: $*" >&2
	exit 1
}
pass() { echo "ok: $*"; }

# Publishes the tarball as release TAG, renamed inside as that version would be.
release() { # tag
	local tag="$1" dir="${rel}/download/$1" re="${work}/repack"
	rm -rf "${re}"
	mkdir -p "${dir}" "${re}"
	tar -xzf "${tarball}" -C "${re}"
	if [[ ${tag} != "${base_tag}" ]]; then
		mv "${re}/mosaicshell-${base_tag}" "${re}/mosaicshell-${tag}"
		printf '%s\n' "${tag}" >"${re}/mosaicshell-${tag}/VERSION.txt"
	fi
	tar -C "${re}" -czf "${dir}/MosaicShell-${tag}-linux-x86_64.tar.gz" "mosaicshell-${tag}"
	# The Windows assets share the file, as in a real release. Releases up to
	# 2026.12.5-b33 wrote it with CRLF line endings; the installer must still read those.
	(cd "${dir}" && {
		sha256sum "MosaicShell-${tag}-linux-x86_64.tar.gz"
		echo "0000000000000000000000000000000000000000000000000000000000000000  MosaicShell-Setup.exe"
	} | sed 's/$/\r/' >SHA256SUMS.txt)
}

install_sh() {
	env -i HOME="${home}" PATH=/usr/bin:/bin USER="${USER:-runner}" \
		MOSAICSHELL_RELEASES_URL="file://${rel}" bash "${here}/mosaicist.sh" "$@"
}

app="${home}/.local/lib/mosaicshell"
desktop="${home}/.local/share/applications/mosaicshell.desktop"

release "${base_tag}"
install_sh --version "${base_tag}" >/dev/null || fail "fresh install exited non-zero"
for exe in Host/MosaicShell.Host Host/MosaicShell.BrowserRelay; do
	[[ -x "${app}/${exe}" ]] || fail "no ${exe} after install"
done
grep -qxF "Exec=\"${app}/Host/MosaicShell.Host\"" "${desktop}" || fail "menu entry does not start this install"
if command -v desktop-file-validate >/dev/null; then
	desktop-file-validate "${desktop}" || fail "menu entry is not valid"
fi
[[ -f "${home}/.local/share/icons/hicolor/256x256/apps/mosaicshell.png" ]] || fail "no icon"
[[ $(readlink "${home}/.local/bin/mosaicshell") == "${app}/Host/MosaicShell.Host" ]] || fail "command link is wrong"
# The Host adds the default modules on its first start; the installer leaves them alone.
[[ ! -e "${home}/.local/share/MosaicShell/Modules" ]] || fail "the installer added modules itself"
# --install-package with no path exits 2 before any window opens.
rc=0
env -u DOTNET_ROOT HOME="${home}" "${app}/Host/MosaicShell.Host" --install-package >/dev/null 2>&1 || rc=$?
[[ ${rc} -eq 2 ]] || fail "the Host does not run on the bundled runtime (exit ${rc})"
pass "fresh install"

install_sh --version "${base_tag}" | grep -q "already installed and up to date" || fail "repeat run did something"
pass "repeat run is a no-op"

release 2999.1.1-b1
# As the Hub does it: with the installed copy of the script, which the update replaces while it runs.
env -i HOME="${home}" PATH=/usr/bin:/bin USER="${USER:-runner}" MOSAICSHELL_PREFIX="${home}/.local" \
	MOSAICSHELL_RELEASES_URL="file://${rel}" bash "${app}/share/mosaicist.sh" --version 2999.1.1-b1 >/dev/null ||
	fail "update exited non-zero"
[[ $(<"${app}/VERSION.txt") == 2999.1.1-b1 ]] || fail "update did not take"
[[ ! -e "${app}.old" && ! -e "${app}.new" ]] || fail "update left a stale folder"
pass "update"

release 2998.1.1-b1
if refusal="$(install_sh --version 2998.1.1-b1 2>&1)"; then fail "downgrade was not refused"; fi
grep -qF "| bash -s -- --version 2998.1.1-b1 --force" <<<"${refusal}" || fail "the refusal does not say how to force it"
pass "downgrade refused"

release 3000.1.1-b1
echo tampered >>"${rel}/download/3000.1.1-b1/MosaicShell-3000.1.1-b1-linux-x86_64.tar.gz"
if install_sh --version 3000.1.1-b1 >/dev/null 2>&1; then fail "tampered download was installed"; fi
[[ $(<"${app}/VERSION.txt") == 2999.1.1-b1 ]] || fail "tampered download changed the install"
pass "tampered download refused"

# Dev builds sort below every release, so any release replaces one without --force.
dev="0.0.0-dev.299912312359.g0000000"
release "${dev}"
install_sh --version "${dev}" --force >/dev/null || fail "dev build did not install"
[[ $(<"${app}/VERSION.txt") == "${dev}" ]] || fail "dev build did not take"
release 2000.1.1-b1
install_sh --version 2000.1.1-b1 >/dev/null || fail "a release did not replace a dev build"
[[ $(<"${app}/VERSION.txt") == 2000.1.1-b1 ]] || fail "release over a dev build did not take"
pass "a release replaces a dev build"

# The Host adds modules on its first start; stand in for that, then check uninstall keeps them.
mkdir -p "${home}/.local/share/MosaicShell/Modules/Tessera"
echo "{}" >"${home}/.local/share/MosaicShell/Modules/Tessera/module.json"
install_sh --uninstall >/dev/null || fail "uninstall exited non-zero"
[[ ! -e ${app} && ! -e ${desktop} && ! -e "${home}/.local/bin/mosaicshell" ]] || fail "uninstall left files"
[[ -d "${home}/.local/share/MosaicShell/Modules/Tessera" ]] || fail "uninstall removed settings or modules"
pass "uninstall keeps settings"
