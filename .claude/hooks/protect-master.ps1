# Claude Code PreToolUse hook: blocks commits and pushes to master, and force pushes.
# It reads the tool call as JSON from stdin. Exit code 0 allows the command, 2 blocks it.
# It catches the usual ways to write these commands; branch protection on GitHub is the real safeguard.

$ErrorActionPreference = 'Stop'

function Block([string]$reason) {
    [Console]::Error.WriteLine($reason)
    exit 2
}

$masterReason = 'Commits and pushes to master are not allowed by the project rules (CLAUDE.md). ' +
    'Create a branch (git checkout -b <name>) and work there. ' +
    'The user opens the pull request on GitHub: provide the compare link and a PR description.'
$forceReason = 'Force pushes are not allowed by the project rules (CLAUDE.md). Ask the user how to proceed.'

try {
    $data = [Console]::In.ReadToEnd() | ConvertFrom-Json
    $command = [string]$data.tool_input.command
    if ($command -notmatch '\bgit\b') { exit 0 }

    $branch = [string](git branch --show-current)
    if ($LASTEXITCODE -ne 0) { throw 'the current Git branch is unknown' }

    # Join continued lines. Drop quoted text with spaces (commit messages), and unquote the rest.
    $command = $command -replace '[\\`]\r?\n', ' '
    $command = [regex]::Replace($command, '"[^"]*"|''[^'']*''', {
        param($match)
        $text = $match.Value.Substring(1, $match.Value.Length - 2)
        if ($text -match '\s') { '_' } else { $text }
    })

    foreach ($part in ($command -split '[;|&\r\n]+')) {
        if ($part -notmatch '(?:^|[\s(])git(?:\.exe)?\s+(?:-c\s+\S+\s+|-\S+\s+)*(?<sub>[a-z][a-z-]*)(?<rest>.*)$') { continue }

        $sub = $Matches['sub']
        $words = @(($Matches['rest'] -replace '[(){}]', ' ') -split '\s+' | Where-Object { $_ })

        # Follow branch changes inside one command, such as: git checkout master && git commit
        if ($sub -eq 'checkout' -or $sub -eq 'switch') {
            $create = -1
            for ($i = 0; $i -lt $words.Count; $i++) {
                if ($words[$i] -match '^(-b|-c|--create|--orphan)$') { $create = $i; break }
            }

            if ($create -ge 0 -and $create + 1 -lt $words.Count) {
                $branch = $words[$create + 1]
            }
            elseif ($words.Count -eq 1 -and $words[0] -notmatch '^-') {
                git show-ref --verify --quiet "refs/heads/$($words[0])"
                if ($LASTEXITCODE -eq 0) { $branch = $words[0] }
            }
            elseif ($words -contains 'master' -and $words -notcontains '--') {
                $branch = 'master'
            }
        }
        elseif ('commit', 'merge', 'cherry-pick', 'revert', 'rebase', 'am' -contains $sub) {
            # Updating master from GitHub (--ff-only) and leaving a failed merge are fine.
            $harmless = @($words | Where-Object { $_ -match '^--(ff-only|abort|quit)$' }).Count -gt 0
            if ($branch -eq 'master' -and -not $harmless) { Block $masterReason }
        }
        elseif ($sub -eq 'push') {
            foreach ($word in $words) {
                if ($word -match '^(--force.*|--mirror|-[a-z]*f[a-z]*|\+.+)$') { Block $forceReason }
                if ($word -match '^(--all|--branches|(.*:)?(refs/heads/)?master)$') { Block $masterReason }
            }

            if ($branch -eq 'master') { Block $masterReason }
        }
    }
}
catch {
    Block "The protect-master hook failed, so the command was blocked: $($_.Exception.Message)"
}

exit 0
