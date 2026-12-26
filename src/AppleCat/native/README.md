# Libraries from others

These are exactly as their makers published them. They are separate files, so they can be replaced with other builds of the same versions.

- `Tolk.dll`: [Tolk](https://github.com/dkager/tolk) by Davy Kager, LGPL 3.
- `nvdaControllerClient64.dll`: the [NVDA controller client](https://github.com/nvaccess/nvda) by NV Access, LGPL 2.1.
- `libotr-5.dll`: [libotr](https://otr.cypherpunks.ca/) 4.1.1 by Ian Goldberg, David Goulet, Rob Smits, Chris Alexander, Willy Lew, Lisa Du and Nikita Borisov, LGPL 2.1.
- `libgcrypt-20.dll`: [libgcrypt](https://gnupg.org/software/libgcrypt/) 1.12.5 by the GnuPG project, LGPL 2.1 or later.
- `libgpg-error-0.dll`: [libgpg-error](https://gnupg.org/software/libgpg-error/) 1.62 by the GnuPG project, LGPL 2.1 or later.

The text of the LGPL 2.1 is in [LGPL-2.1.txt](LGPL-2.1.txt).

## Where the last three come from

They were built by [MSYS2](https://www.msys2.org/), from its ucrt64 packages. The checksums are the ones that MSYS2 publishes for the packages.

- `mingw-w64-ucrt-x86_64-libotr-4.1.1-6-any.pkg.tar.zst`
  SHA-256 `15bf8b96ba85d6a983a3cb0981896e795bd8baa74d8e7ce9b4320adcaf415522`
- `mingw-w64-ucrt-x86_64-libgcrypt-1.12.5-1-any.pkg.tar.zst`
  SHA-256 `43833cd3f842660d4889404953aab0795c8ae364be8d648ac31e11c06238decc`
- `mingw-w64-ucrt-x86_64-libgpg-error-1.62-1-any.pkg.tar.zst`
  SHA-256 `7709e98149f27e76fb073b7e10ca786ad51e4d4ab393ba19b23c18cda1a86d06`

The packages are at <https://repo.msys2.org/mingw/ucrt64/>. Their source code, with MSYS2's changes and build scripts, is at <https://repo.msys2.org/mingw/sources/>, as `mingw-w64-NAME-VERSION.src.tar.zst`.
