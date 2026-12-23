#!/usr/bin/env bash
set -euo pipefail

manifest=${1:?usage: repo-json.sh <manifest> <tag> <changelog file> <repository>}
tag=${2:?missing the tag}
notes=${3:?missing the changelog file}
repository=${4:?missing the repository}

zip="https://github.com/$repository/releases/download/$tag/CollectionSync.zip"

jq --arg zip "$zip" --rawfile changelog "$notes" --arg updated "$(date +%s)" '[. + {
	DownloadLinkInstall: $zip,
	DownloadLinkUpdate: $zip,
	DownloadLinkTesting: $zip,
	Changelog: ($changelog | rtrimstr("\n")),
	LastUpdate: $updated,
	IsHide: false,
	IsTestingExclusive: false
}]' "$manifest"
