"""Command-line entry point for the existing PVP v2 implementation."""
import sys

sys.dont_write_bytecode = True
from p10_pvp_v2.cli import main

if __name__ == "__main__":
    main()
