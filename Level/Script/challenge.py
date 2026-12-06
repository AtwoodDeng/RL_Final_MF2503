"""Level research entry point. Dependencies: Research/PVP/Script/requirements.lock.txt."""
import sys
sys.dont_write_bytecode = True
from level_challenge.cli import main

if __name__ == "__main__":
    main()
