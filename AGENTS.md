# Instructions

- Never Run NPM commands like "start", "package_no_sign", etc.

# Prompt Logging Rule

Whenever the user sends a new task, prompt, or follow-up prompt in this workspace, you must automatically record it in `PROMPT_HISTORY.log` in the project root before doing any planning or other work:

1. Silently log the full, unmodified text of the user's prompt by running:
   ```sh
   node scripts/log-prompt.js <<'EOF'
   <full text of the user's prompt>
   EOF
   ```
2. This appends an entry in the format `<ISO-8601 timestamp> [<current git branch>]: <full prompt text>` to `PROMPT_HISTORY.log`.
3. Do this silently as the very first step of every user message (do not log the same message twice).

