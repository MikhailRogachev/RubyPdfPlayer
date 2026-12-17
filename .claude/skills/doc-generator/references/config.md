# Documentation settings (`documentation/DOCS-CONFIG.md`)

Read this when `documentation/DOCS-CONFIG.md` doesn't exist yet (workflow step 2).

## Where it lives

`documentation/DOCS-CONFIG.md`: all documentation files, settings included, stay in
`documentation/`; only the index is the root `README.md`. Don't add a section to CLAUDE.md.

## How to create it

1. Explore first (workflow step 3) and pre-fill what the repository tells you.
   Known for this project: the UI is in English; the users are language students
   who learn German, English or Russian; there is no `documentation/` folder at the
   start, and the root `README.md` has only a title and one sentence.
2. Ask the user only what the code can't answer, in one message, at most four
   questions:
   - Who reads each part: students, teachers, developers, agents?
   - Language of the docs? The user guide can have another language than the
     developer docs; UI labels stay in English, as on screen.
   - Which layers are needed now (user guide, architecture, reference, how-to)?
   - Anything to exclude?
3. Show the filled file together with the plan (step 5).

## Template

```markdown
# Documentation settings

- Readers: user-guide.md → {language students, not programmers};
  architecture, reference, howto → {developers new to the project}
- Language: user guide {en | de | ru}; developer docs {en}
- Location: README.md in the project root (index); everything else in documentation/
  (user-guide.md, img/, architecture.md, reference/, howto/)
- Layers: {user guide, architecture, reference, how-to} (drop what's not needed)
- Exclude: bin/, obj/, .vs/, TestResults/, .claude/
- Last documented: {date}, commit {hash}{, plus uncommitted changes}
```

The "Last documented" line lets a later run update only what changed:
`git diff <hash> --stat -- '*.cs' '*.xaml' '*.csproj'`.
