# Catalogs and scores

Generate keys from settings rather than passing platform resource IDs from game code. Preserve a used board's GUID and definition version through key renames. Changed bounds, units, directions, score types, or fields require a new board/resource. Settings retain ownership of applied resource definitions, so deleting a row does not permit reusing its ID with another definition.

Use integer units such as milliseconds. A field digit is x-min when its direction matches the console or max-x otherwise. Two fields encode digit1*(max2-min2+1)+digit2. Validation uses BigInteger across the full domain; encoding/decoding never uses double or clamps. Runtime arithmetic remains checked when the radix is 2^63 after a constant field.

Check row.Flags before reading Score. Invalid encoding retains raw/rank without inventing a decoded score. Positive nullable metadata does not affect sorting and may not update when the server retains an older best.

Merge pages by board/player identity, updating repeated rows with newer data. Rank comes from the platform. Discard retained data on invalidation; pages/cursors are not persistent snapshots.

See the [main README](../../README.md).
