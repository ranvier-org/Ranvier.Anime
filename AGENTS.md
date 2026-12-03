# Repository development

## Native build runner

Use `./build.sh` from the repository root or `build.cmd` from Windows cmd.
The launcher publishes the Build project on demand and reuses its executable in
`.artifacts/build/`. Run `./build.sh --schema` to list commands and options,
`./build.sh ci --explain` to inspect the verification stages, and `./build.sh ci` to run them.

Run `./build.sh check` to check the projects in both .NET solutions with rfs. Build Debug
references first. The browser Motion project uses Fickl's injected Fable references.
Run `./build.sh native browser` for that project. The bindings tests generate invalid projects
to verify compiler rejection, which a recursive directory scan will also discover.
