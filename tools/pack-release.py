"""Build the tagged runtime projects, then check their identities and restore provenance."""

import os
from pathlib import Path
import subprocess
import sys
import xml.etree.ElementTree as ET
from zipfile import ZipFile


def check_metadata(metadata, package_id, version, commit):
    repository = metadata.find("{*}repository")
    if (metadata.findtext("{*}id") != package_id
            or metadata.findtext("{*}version") != version
            or repository is None or repository.get("commit") != commit):
        raise ValueError(f"Unexpected identity, version, or source commit for {package_id}")


def pack(source, version, output):
    source = Path(source).resolve()
    output = Path(output).resolve()
    output.mkdir(parents=True, exist_ok=True)
    packages = output / "packages"
    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=source, text=True).strip()

    # The engine solution is the reviewed list. Keep examples and tests out of the feed.
    solution = ET.parse(source / "HypnoTech.slnx")
    projects = [p.get("Path") for p in solution.findall(".//Project")
                if p.get("Path").startswith("src/") and p.get("Path").endswith(".csproj")]
    package_ids = sorted(Path(project).stem for project in projects)
    if not projects or len(set(package_ids)) != len(projects):
        raise ValueError("Expected unique runtime projects in HypnoTech.slnx")
    runtime = ET.Element("Solution")
    for project in projects:
        ET.SubElement(runtime, "Project", Path=str(source / project))
    slnx = output / "Runtime.slnx"
    ET.ElementTree(runtime).write(slnx)
    subprocess.run([
        "dotnet", "pack", str(slnx), "-c", "Release", "-m:1", "-o", str(packages),
        f"-p:Version={version}", f"-p:RepositoryCommit={commit}",
        f"-p:HypnoTechSourceRoot={source}", "-p:ContinuousIntegrationBuild=true",
        f"-p:CustomAfterMicrosoftCommonTargets={Path(__file__).with_name('pack-release.targets').resolve()}",
    ], cwd=source, check=True)

    expected = {f"{package_id}.{version}.nupkg" for package_id in package_ids}
    if {file.name for file in packages.glob("*.nupkg")} != expected:
        raise ValueError("Package files differ from the release solution's runtime projects")
    for package_id in package_ids:
        with ZipFile(packages / f"{package_id}.{version}.nupkg") as archive:
            metadata = ET.fromstring(archive.read(f"{package_id}.nuspec")).find("{*}metadata")
            check_metadata(metadata, package_id, version, commit)
            for dep in metadata.findall(".//{*}dependency"):
                if dep.get("id").startswith("HypnoTech.") and (
                        dep.get("id") not in package_ids or dep.get("version") != version):
                    raise ValueError(f"Unexpected internal dependency in {package_id}: {dep.attrib}")
            required = {"LICENSE.md", "NOTICE", "README.md", "THIRD_PARTY_NOTICES.md"}
            if not required.issubset(archive.namelist()):
                raise ValueError(f"Missing release notices in {package_id}")
    (output / "package-ids").write_text("\n".join(package_ids) + "\n")

    # The probe restores every exact package version using the tagged engine's SDK.
    probe = output / "probe"
    probe.mkdir(exist_ok=True)
    (probe / "global.json").write_bytes((source / "global.json").read_bytes())
    project = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    framework = ET.parse(source / projects[0]).findtext(".//TargetFramework")
    ET.SubElement(ET.SubElement(project, "PropertyGroup"), "TargetFramework").text = framework
    references = ET.SubElement(project, "ItemGroup")
    for package_id in package_ids:
        ET.SubElement(references, "PackageReference", Include=package_id, Version=f"[{version}]")
    ET.ElementTree(project).write(probe / "Probe.csproj")
    owner = os.environ["GITHUB_REPOSITORY_OWNER"]
    config = ET.Element("configuration")
    sources = ET.SubElement(config, "packageSources")
    ET.SubElement(sources, "clear")
    mapping = ET.SubElement(config, "packageSourceMapping")
    for key, url, pattern in [
        ("github", f"https://nuget.pkg.github.com/{owner}/index.json", "HypnoTech.*"),
        ("nuget.org", "https://api.nuget.org/v3/index.json", "*"),
    ]:
        ET.SubElement(sources, "add", key=key, value=url)
        ET.SubElement(ET.SubElement(mapping, "packageSource", key=key), "package", pattern=pattern)
    ET.ElementTree(config).write(probe / "NuGet.Config")
    print(f"Validated {len(package_ids)} release packages from {commit}", flush=True)


def verify_restore(cache, ids_file, version, commit):
    ids = Path(ids_file).read_text().splitlines()
    for package_id in ids:
        name = package_id.lower()
        nuspec = Path(cache) / name / version.lower() / f"{name}.nuspec"
        check_metadata(ET.parse(nuspec).find("{*}metadata"), package_id, version, commit)
    print(f"Restored and verified all {len(ids)} packages at {version} from {commit}")


if __name__ == "__main__":
    if sys.argv[1] == "verify-restore":
        verify_restore(*sys.argv[2:])
    else:
        pack(*sys.argv[1:])
