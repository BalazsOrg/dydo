namespace DynaDocs.Services;

internal static class DytestInstall
{
    public const string Missing =
        "DYTEST is not installed: no runnable dytest on PATH. Install the pinned v0.2.0 from github.com/BalazsOrg/dytest: pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0' (see its docs/install.md).";
}
