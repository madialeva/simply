# Simply

Simply is a large language model inference engine written from scratch in C# and CUDA, in the spirit of [llama.cpp](https://github.com/ggml-org/llama.cpp). It is a learning project: the goal is to understand every piece of an inference engine by building it, from reading a model file to generating text on the GPU with custom quantization kernels.

> **Status:** early development. The solution skeleton is in place, and no model runs yet.

## What the project covers

The work is split into phases. Each one ends with a milestone checked against llama.cpp running the same model.

| Phase | What gets built |
|---|---|
| 0. Test bench | CI, llama.cpp as the reference oracle, downloads of the reference models, measured memory bandwidth ceilings |
| 1. From file to tokens | Zero-copy GGUF reader over memory-mapped files, model inspector, byte-level BPE tokenizer |
| 2. Transformer on the CPU | FP32 forward pass (RMSNorm, RoPE, grouped-query attention with a KV cache, SwiGLU), sampling and chat, SIMD and multithreading with no allocations per token |
| 3. GPU with cuBLAS | FP16 CUDA backend: cuBLAS for the matrix products and simple custom kernels for the rest |
| 4. Quantization and custom kernels | Block quantization (GGML's Q8_0 and Q4_0 first, then custom variants) and CUDA kernels that dequantize on the fly |

The reference model is [Qwen2.5-0.5B-Instruct](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF) in GGUF format. The detailed roadmap, written in Spanish, is in [docs/engine-inferencia-roadmap.md](docs/engine-inferencia-roadmap.md).

## Tech stack

| Area | Technology | Used for |
|---|---|---|
| Platform | Linux x64 | The only supported target |
| Language and runtime | C# 14 on .NET 10 (`net10.0`) | Orchestration, model formats, tokenizer, memory management and CPU operators |
| Memory and data layout | `NativeMemory`, `MemoryMappedFile`, `Span<T>`, unsafe pointers, `[InlineArray]`, `[StructLayout]` | Zero-copy weights and no allocations in the token loop |
| CPU math | `System.Numerics.Tensors` (`TensorPrimitives`) and hardware intrinsics (`System.Runtime.Intrinsics`, AVX2 and FMA) | Vectorized operators |
| Text processing | Source-generated regular expressions, UTF-8 spans, dictionary `AlternateLookup` | Allocation-free tokenizer |
| Command line | `System.CommandLine` | The `simply` tool: one executable with a subcommand per engine feature |
| Native interop | Source-generated `[LibraryImport]` bindings | Calls into the CUDA libraries |
| GPU | CUDA 13: Driver API (`libcuda`) and cuBLAS (`libcublas`) | Device memory, kernel launches and FP16 matrix products |
| GPU kernels | CUDA C++ compiled with `nvcc` to PTX and cubin | Normalization, RoPE, attention and quantized matrix-vector products |
| Testing | xUnit v3 on Microsoft.Testing.Platform | Unit tests and numerical checks, run with `dotnet test` or as a standalone executable |
| Performance | BenchmarkDotNet behind `simply bench`, Nsight Systems (`nsys`), Nsight Compute (`ncu`) | Benchmark suites of the engine and the machine, GPU timelines and per-kernel metrics |
| Models | GGUF files from Hugging Face | Weights, tokenizer and model metadata |
| Reference | llama.cpp v1.1.0 (`llama-tokenize`, `llama-eval-callback`, `llama-completion`, `llama-perplexity`, `llama-bench`, `llama-quantize`) | Oracle for tokens, intermediate tensors, generation, perplexity and speed; never a dependency |
| Build | .NET SDK and test runner set in `global.json`, `Simply.slnx`, Central Package Management, `Directory.Build.props`, `.editorconfig` with analyzers | Reproducible builds with warnings treated as errors |
| Specs | [OpenSpec](https://github.com/Fission-AI/OpenSpec) | Spec-driven changes, stored in `openspec/` |
| Project management | GitHub issues, milestones, Projects and pull requests; GitHub Actions and Dependabot | Planning, review, and continuous integration on every pull request |
| AI agents | [AGENTS.md](AGENTS.md) | Conventions for AI coding assistants |

Production code only takes NuGet packages that provide generic infrastructure. Packages that implement pieces of the engine, such as inference runtimes, GGUF readers, tokenizers, quantizers or kernels, are deliberately left out.

## Requirements

- Linux x64.
- .NET 10 SDK; the exact version is pinned in `global.json`.
- From Phase 3 on: CUDA Toolkit 13.5 or later, an NVIDIA driver from the 620 branch or later, and a GPU with compute capability 7.5 (Turing) or newer. Development happens on an RTX 3050 Laptop GPU (Ampere, 4 GB).
  - The driver must match the toolkit: an older one still runs machine code built by CUDA 13.5, but it cannot load its PTX (`cuModuleLoad` fails with error 222, `CUDA_ERROR_UNSUPPORTED_PTX_VERSION`).
  - On Oracle Linux 9, the 615 and 620 branches only come with the open kernel modules: use the `nvidia-driver:open-dkms` stream. The `latest-dkms` stream, with the closed modules, stops at the 610 branch, which supports up to CUDA 13.3.
- About 2.4 GB of disk for the downloaded reference models, and 2.5 GB more for the F32 model derived with llama.cpp.
- Optional, to build llama.cpp as the oracle: git, CMake 3.24 or later and GCC 16 (`gcc-toolset-16` on Oracle Linux 9), plus, for its CUDA variant, a CUDA Toolkit whose `nvcc` accepts GCC 16 (13.5 or later).
- Optional: Node.js with the OpenSpec CLI for the spec workflow.

## Build and test

```bash
dotnet build Simply.slnx -warnaserror
dotnet test Simply.slnx
dotnet format Simply.slnx --verify-no-changes
```

Build outputs go to `artifacts/`, which git ignores.

The version in `Directory.Build.props` must match the suffix of the development or release branch it targets. Check it with the branch name:

```bash
eng/check-version.sh develop/v1.0.0
```

The engine is used through a single command-line tool, `simply`, with one subcommand per feature in the style of `docker`. Every command and subcommand has its own `--help`:

```bash
dotnet run --project src/Simply.Cli -- --help
```

Benchmarks are a command of the tool too, `simply bench <suite>`, and only measure Release builds. The first suite reads memory blocks that fit in L2, in L3 or only in RAM, with one thread and with all of them, and reports GB/s. `--quick` gives an estimate in under a minute:

```bash
dotnet run -c Release --project src/Simply.Cli -- bench memory --quick
```

The tests run on [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro), which `global.json` selects for `dotnet test`. The test project is also an executable that takes the same options as `dotnet test`, for example:

```bash
dotnet run --project tests/Simply.Core.Tests -- --list-tests
dotnet run --project tests/Simply.Core.Tests -- --filter-class Simply.Core.Tests.EngineInfoTests
```

### Reference models

`simply pull` downloads the reference models from Hugging Face and verifies them. The catalog, [src/Simply.Core/Store/catalog.json](src/Simply.Core/Store/catalog.json), pins each model to its origin, a size and a SHA-256, and a model only counts when both match. The origin is a commit of a Hugging Face repository or, for a derived model, the catalog model that llama.cpp converts. Models are named `<name>:<tag>`, where the tag is the type of the weights with its GGML name:

| Model | Size | Origin |
|---|---|---|
| `qwen2.5-0.5b-instruct:f32` | 2.53 GB | Derived from `qwen2.5-0.5b-instruct:f16` with llama.cpp |
| `qwen2.5-0.5b-instruct:f16` | 1.27 GB | [Qwen/Qwen2.5-0.5B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF) |
| `qwen2.5-0.5b-instruct:q8_0` | 675.7 MB | [Qwen/Qwen2.5-0.5B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF) |
| `qwen2.5-0.5b-instruct:q4_0` | 428.7 MB | [Qwen/Qwen2.5-0.5B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF) |
| `stories260k:f32` | 1.2 MB | [ggml-org/test-model-stories260K](https://huggingface.co/ggml-org/test-model-stories260K) |

```bash
dotnet run --project src/Simply.Cli -- list
dotnet run --project src/Simply.Cli -- pull qwen2.5-0.5b-instruct:q4_0
dotnet run --project src/Simply.Cli -- pull --all
dotnet run --project src/Simply.Cli -- list --verify
```

A model already on disk is only verified, and one that does not match the catalog is downloaded again. An interrupted download, by Ctrl+C or a network error, keeps its `.partial` file and resumes where it stopped the next time. `simply list` judges each model by the size of its file, which is instant. `simply list --verify` also computes the SHA-256 of the downloaded models without downloading anything, marks each one as `verified` or `damaged`, and exits with 1 if any is damaged; `simply pull` repairs it.

The models go to `artifacts/models/` of the clone that contains the executable, or else of the clone that contains the current directory. Set `SIMPLY_MODELS_DIR` to keep them somewhere else, for example to share them between clones or to use a published `simply` outside a clone. Tests marked `Category=RequiresModel` find the models by name through `ModelStore`, and say which `simply pull` command downloads a missing one.

### llama.cpp, the reference oracle

Every milestone is checked against llama.cpp running the same model. llama.cpp is an external tool, never a dependency of the engine. `eng/llama.cpp/build.sh` builds the release pinned in [eng/llama.cpp/version.env](eng/llama.cpp/version.env), `v1.1.0`, in two variants under `artifacts/llama.cpp/`:

| Variant | Tools | Used for |
|---|---|---|
| `cpu` | `artifacts/llama.cpp/cpu/bin/` | Numerical fixtures: no operation goes to the GPU |
| `cuda` | `artifacts/llama.cpp/cuda/bin/` | Performance reference, built for the GPU of the machine |

```bash
eng/llama.cpp/build.sh       # both variants
eng/llama.cpp/build.sh cpu   # only the CPU variant, without the CUDA Toolkit
```

- **Version:** the script downloads only the pinned commit, and refuses to build if the tag no longer points to it.
- **Compiler:** both variants are built with GCC 16, which is also the host compiler of `nvcc`. The `nvcc` of CUDA 13.5 accepts up to GCC 16, and the one of CUDA 13.3 only up to GCC 15; before building anything, the script checks that `nvcc` accepts it. If `gcc` and `g++` in the `PATH` are another major version, run `source /opt/rh/gcc-toolset-16/enable` first, or point `CC` and `CXX` to GCC 16.
- **Compiler changes:** each variant records in `compilers.txt` the compilers it was configured with. When GCC or `nvcc` change, even behind the same path, the script builds that variant again from scratch.
- **Tools:** only the ones the oracle uses: `llama-tokenize`, `llama-eval-callback`, `llama-completion`, `llama-perplexity`, `llama-bench` and `llama-quantize`.
- **Time:** the CPU variant takes about a minute and a half and the CUDA variant about ten minutes, on 12 threads. Running the script again only rebuilds what changed.

The F32 version of Qwen2.5-0.5B-Instruct, which Phase 2 computes on, is not published.

```bash
eng/llama.cpp/derive-models.sh
```

- **What it does:** generates `qwen2.5-0.5b-instruct:f32` from the F16 model with `llama-quantize` of the CPU variant, and checks it against the catalog. It builds llama.cpp and downloads the F16 model when needed.
- **Reproducible:** the result is byte-identical on every run.
- **With `simply pull`:** it only verifies a derived model, and `simply pull --all` skips one that is not on disk.

The outputs of the oracle are kept as small text fixtures in `tests/`. Each one starts with a header that records the llama.cpp version, commit, variant and compiler, the model with its SHA-256, and the command that produced it; the [roadmap](docs/engine-inferencia-roadmap.md) describes the format.

### Continuous integration

Every pull request towards a `develop/**` or `release/**` branch runs the [CI workflow](.github/workflows/ci.yml) in GitHub Actions, which repeats the checks above on Linux x64: the version against the target branch, formatting, a build without warnings, the tests and `openspec validate --all --strict`. The tests run twice, with the SIMD instructions of the runner CPU and with AVX2 disabled (`DOTNET_EnableAVX2=0`), so that the engine stays correct on any x64 CPU. A single `CI result` check sums up the run, and the test reports are kept as artifacts of each run.

The runners have neither an NVIDIA GPU nor the models, so tests that need them carry the `Category=RequiresGpu` or `Category=RequiresModel` trait and are excluded from CI. Locally, `dotnet test Simply.slnx` runs them along with the rest, so run it before merging a change that touches them.

### Dependency updates

[Dependabot](.github/dependabot.yml) proposes weekly updates for everything the repository pins, one grouped pull request per ecosystem: the GitHub Actions of the workflows, the .NET SDK in `global.json` (within .NET 10; moving to a new major version is a deliberate decision), the NuGet packages in `Directory.Packages.props` and the OpenSpec CLI in `eng/openspec/`. A new version waits seven days before it is proposed. Known-vulnerable NuGet packages already break the restore, because the SDK audits them and warnings are errors.

## Build from source

Simply is not distributed as binaries: like llama.cpp, you clone the repository and build it on your own machine. The .NET JIT compiles for the CPU the tool runs on, so there is nothing to tune for your processor. From Phase 3 on, the build also compiles the CUDA kernels for your GPU, and builds `simply` for the CPU only when the CUDA Toolkit is missing.

To use `simply` from any directory, publish it to a folder in your `PATH`:

```bash
dotnet publish src/Simply.Cli -c Release -o ~/.local/share/simply
export PATH="$HOME/.local/share/simply:$PATH"
simply --help
```

Outside a clone, set `SIMPLY_MODELS_DIR` so that `simply pull` and `simply list` know where the models are.

## Repository layout

```text
src/Simply.Core/       engine core: GGUF, memory, tokenizer, tensors, compute backends, interop and models
src/Simply.Kernels/    CUDA kernel sources (.cu)
src/Simply.Benchmarks/ benchmark suites run by simply bench
src/Simply.Cli/        the simply command-line tool, one subcommand per feature
tests/                 xUnit tests for the core and for the command-line tool
docs/                  roadmap and reviews (in Spanish), plus standalone examples
openspec/              specs and change history
eng/                   engineering scripts and MSBuild targets
artifacts/             build outputs, downloaded models and the llama.cpp builds, not versioned
```

## Working with OpenSpec

CI pins the CLI version in `eng/openspec/package.json`. Install that version and check the specs:

```bash
npm install -g @fission-ai/openspec@$(node -p "require('./eng/openspec/package.json').devDependencies['@fission-ai/openspec']")
eng/check-openspec-version.sh
openspec validate --all --strict
```

`eng/check-openspec-version.sh` tells you when your CLI and the pinned one drift apart, and how to align them. The instruction files that OpenSpec generates for each AI assistant (`.agents/`, `.claude/`…) are local and ignored by git. After cloning, `openspec init --tools <tool>` generates them again while keeping `openspec/config.yaml`, and `openspec update` keeps them current.

## License

Simply is released under the [MIT License](LICENSE).
