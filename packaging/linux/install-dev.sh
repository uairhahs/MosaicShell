#!/usr/bin/env bash
# Build this checkout and install it over the current user's MosaicShell, through
# the same installer a release uses. Settings and modules are kept.
#
#   packaging/linux/install-dev.sh [mosaicist.sh options, e.g. --no-restart]
#
# The build is versioned 0.0.0-dev.<UTC time>.g<commit> (build-tarball.sh), which
# every release is newer than, so the next update to a release needs no --force.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "${work}"' EXIT

"${here}/build-tarball.sh" "" "${work}"
tarballs=("${work}"/MosaicShell-*-linux-x86_64.tar.gz)
name="$(basename "${tarballs[0]}")"
version="${name#MosaicShell-}"
version="${version%-linux-x86_64.tar.gz}"

# Laid out as a GitHub release, which is what the installer reads.
release="${work}/download/${version}"
mkdir -p "${release}"
mv "${tarballs[0]}" "${release}/"
(cd "${release}" && sha256sum "${name}" >SHA256SUMS.txt)

# --force: a dev build ranks below the release it goes over.
MOSAICSHELL_RELEASES_URL="file://${work}" bash "${here}/mosaicist.sh" --version "${version}" --force "$@"
