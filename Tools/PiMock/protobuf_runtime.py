# SPDX-License-Identifier: MIT
"""Load the pinned physics v0.4 schema without requiring another checkout."""
import importlib.util
import pathlib
import sys
import tempfile


def load_motion_v04(schema):
    try:
        from grpc_tools import protoc
    except ImportError as error:
        raise RuntimeError("Install the mock dependencies: python -m pip install -r Tools/PiMock/requirements.txt") from error
    schema = pathlib.Path(schema).resolve()
    with tempfile.TemporaryDirectory(prefix="motion_tennis_v04_") as output:
        result = protoc.main(["protoc", f"-I{schema.parent}", f"--python_out={output}", str(schema)])
        if result != 0:
            raise RuntimeError(f"Protobuf generation failed for {schema.name}; protoc returned {result}.")
        module_path = pathlib.Path(output) / "motion_v04_pb2.py"
        spec = importlib.util.spec_from_file_location("motion_v04_pb2", module_path)
        if spec is None or spec.loader is None:
            raise RuntimeError("Generated motion_v04_pb2 module is unavailable.")
        module = importlib.util.module_from_spec(spec)
        sys.modules[spec.name] = module
        spec.loader.exec_module(module)
        return module
