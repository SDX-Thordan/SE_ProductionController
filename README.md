# Production Controller

A Space Engineers mod that automates assembler quue management based on configurable quotas.

## Features

- **Automatic Production**: Maintains target inventory levels by automatically queuing items
- **Quota Modes**:
  - **Exact**: Assembles when below target, disassembles when above
  - **Minimum [M]**: Assembles when below target, never disassembles
  - **Limit [L]**: Never assembles, disassembles when above target
- **Automatic Distribution**: Automatically distributes work across all functional assemblers
- **Manual Ignore**: Tag assemblers with `!Manual` to exclude them from automation
- **Multiplayer Ready**: Optimized for dedicated servers with proper client-server sync

## Usage

### Basic Setup

1. Place a **Production Controller** block on your grid (looks like a programmable block for now)
2. Open the terminal of the block
3. Configure quotas in the **Custom Data** field:

```ini
[Quota]
Ingot/Iron = 10000
Ingot/Silicon = 5000M
Component/SteelPlate = 3000
Component/Computer = 500
Component/Display = 100L
```

### Quota Syntax

```
Type/Subtype = Amount[Mode]
```

- **Type/Subtype**: Item identifier (e.g., `Ingot/Iron`, `Component/SteelPlate`)
- **Amount**: Target quantity
- **Mode** (optional):
  - *(none)* or `E` = Exact (default)
  - `M` = Minimum (only produce, never disassemble)
  - `L` = Limit (only disassemble, never produce)

### Terminal Controls/Buttons

**Automatic Production** (toggle)
- On: Controller automatically mainteins quotas every ~1.67 seconds (clears assembler queues and distributes again)
- Off: Only manual Force Quota button works

**Force Quota Now** (button)
- Clears all assembler queues
- Immediately queues production to meet quotas
- Debounced to prevent spam

### Assembler Behavior

- **Included**: All functional and enabled assemblers on the same grid (no subgrids)
- **Excluded**:
  - Assemblers tagged with `!Manual` in their name (todo: make case insensitive)
  - Non-functional or disabled assemblers
