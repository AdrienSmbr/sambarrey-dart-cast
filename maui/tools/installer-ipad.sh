#!/usr/bin/env bash
# Installe Sambarrey Dart sur l'iPad mini 2 (iOS 12.5.8), signee pour un an.
# A refaire une fois par an, avant la date de fin affichee a la fin du script.
#
#   maui/tools/installer-ipad.sh            compile, signe en ad hoc, installe sur l'iPad branche
#   maui/tools/installer-ipad.sh --essai    compile et signe, n'installe pas
#
# Ce qu'il faut sur le Mac :
#   - Xcode, connecte au compte Apple personnel (Reglages, Comptes), equipe de DART_EQUIPE ;
#   - le SDK .NET 10 avec les charges ios et maui (dotnet workload install maui) ;
#   - ios-deploy (brew install ios-deploy) : Xcode ne sait plus parler a un iPad sous iOS 12 ;
#   - l'iPad branche en USB, deverrouille, et deja enregistre dans le compte Apple
#     (developer.apple.com, Devices). Son identifiant est dans IPAD_UDID ci-dessous.
# Aucune cle n'est lue : la signature passe par le compte deja connecte dans Xcode,
# qui fabrique lui-meme le certificat de distribution et le profil ad hoc.
#
# Pourquoi ces reglages :
#   - net10.0-ios26.0 : les liaisons iOS 26.0 de .NET 10 acceptent encore iOS 12.2 ; celles de 27.0 exigent iOS 15.
#   - ValidateXcodeVersion=false : ces liaisons demandent Xcode 26, on compile avec le Xcode installe.
#   - le build est d'abord signe en developpement (certificat local), puis Xcode le resigne en ad hoc
#     a l'export : le certificat de distribution est garde par Apple, pas dans le trousseau.
# Compatible avec le bash 3.2 du Mac.
set -Eeuo pipefail

# Identifiants propres au Mac et a l'iPad : jamais dans le depot public. Ils viennent de
# maui/tools/installer-ipad.local (non suivi par git, deux lignes DART_EQUIPE=... et DART_IPAD_UDID=...)
# ou de l'environnement.
LOCAL="$(cd "$(dirname "$0")" && pwd)/installer-ipad.local"
if [ -f "$LOCAL" ]; then . "$LOCAL"; fi
EQUIPE="${DART_EQUIPE:?Renseigne DART_EQUIPE (equipe Apple) dans maui/tools/installer-ipad.local}"
PAQUET="com.sambarrey.dart"
IPAD_UDID="${DART_IPAD_UDID:?Renseigne DART_IPAD_UDID (identifiant de l iPad) dans maui/tools/installer-ipad.local}"
CIBLE="net10.0-ios26.0"
DOTNET="${DOTNET:-dotnet}"

RACINE="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJET="$RACINE/src/SambarreyDart.App/SambarreyDart.App.csproj"
SORTIE="$RACINE/src/SambarreyDart.App/bin/ipad"
NOM_APP="SambarreyDart.App"

erreur() { echo "ERREUR : $*" >&2; exit 1; }
etape() { echo; echo "== $* =="; }

ESSAI=0
[[ "${1:-}" == "--essai" ]] && ESSAI=1

[[ "$(uname)" == Darwin ]] || erreur "ce script ne tourne que sur le Mac."
command -v xcodebuild >/dev/null || erreur "Xcode est absent."
command -v "$DOTNET" >/dev/null || erreur "dotnet est absent (ou donne son chemin : DOTNET=/chemin/dotnet)."
[[ -f "$PROJET" ]] || erreur "projet introuvable : $PROJET"
if [[ $ESSAI == 0 ]]; then
	command -v ios-deploy >/dev/null || erreur "ios-deploy est absent : brew install ios-deploy"
fi

# Le certificat de developpement personnel sert seulement au premier build ; l'export le remplace.
CERTIFICAT="$(security find-identity -v -p codesigning | sed -n 's/.*"\(Apple Development: [^"]*\)".*/\1/p' | while read -r nom; do
	if security find-certificate -c "$nom" -p 2>/dev/null | openssl x509 -noout -subject 2>/dev/null | grep -q "OU=$EQUIPE"; then echo "$nom"; break; fi
done)"
[[ -n "$CERTIFICAT" ]] || erreur "aucun certificat « Apple Development » de l'equipe $EQUIPE dans le trousseau. Ouvre Xcode, Reglages, Comptes, Manage Certificates, et ajoute « Apple Development »."

etape "Compilation ($CIBLE, Release)"
rm -rf "$SORTIE"; mkdir -p "$SORTIE"
( cd "$RACINE" && "$DOTNET" build "$PROJET" -c Release -f "$CIBLE" -r ios-arm64 \
	-p:ValidateXcodeVersion=false \
	-p:CodesignKey="$CERTIFICAT" \
	-p:CodesignProvision="iOS Team Provisioning Profile: *" \
	-nologo -v:m ) || erreur "la compilation a echoue."

APP="$RACINE/src/SambarreyDart.App/bin/Release/$CIBLE/ios-arm64/$NOM_APP.app"
[[ -d "$APP" ]] || erreur "appli introuvable apres la compilation : $APP"
lire() { /usr/libexec/PlistBuddy -c "Print :$1" "$APP/Info.plist"; }
[[ "$(lire CFBundleIdentifier)" == "$PAQUET" ]] || erreur "identifiant inattendu : $(lire CFBundleIdentifier)"
[[ "$(lire MinimumOSVersion)" == 12.* ]] || erreur "l'appli ne vise plus iOS 12 (MinimumOSVersion $(lire MinimumOSVersion)) : elle ne s'installerait pas sur l'iPad mini 2."

etape "Mise en archive"
ARCHIVE="$SORTIE/SambarreyDart.xcarchive"
mkdir -p "$ARCHIVE/Products/Applications" "$ARCHIVE/dSYMs"
cp -R "$APP" "$ARCHIVE/Products/Applications/"
[[ -d "$APP.dSYM" ]] && cp -R "$APP.dSYM" "$ARCHIVE/dSYMs/"
cat > "$ARCHIVE/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
	<key>ApplicationProperties</key><dict>
		<key>ApplicationPath</key><string>Applications/$NOM_APP.app</string>
		<key>Architectures</key><array><string>arm64</string></array>
		<key>CFBundleIdentifier</key><string>$PAQUET</string>
		<key>CFBundleShortVersionString</key><string>$(lire CFBundleShortVersionString)</string>
		<key>CFBundleVersion</key><string>$(lire CFBundleVersion)</string>
		<key>SigningIdentity</key><string>$CERTIFICAT</string>
		<key>Team</key><string>$EQUIPE</string>
	</dict>
	<key>ArchiveVersion</key><integer>2</integer>
	<key>CreationDate</key><date>$(date -u +%Y-%m-%dT%H:%M:%SZ)</date>
	<key>Name</key><string>Sambarrey Dart</string>
	<key>SchemeName</key><string>Sambarrey Dart</string>
</dict></plist>
PLIST

etape "Signature ad hoc par Xcode (compte personnel, equipe $EQUIPE)"
cat > "$SORTIE/export.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
	<key>method</key><string>release-testing</string>
	<key>teamID</key><string>$EQUIPE</string>
	<key>signingStyle</key><string>automatic</string>
	<key>compileBitcode</key><false/>
	<key>stripSwiftSymbols</key><false/>
	<key>thinning</key><string>&lt;none&gt;</string>
</dict></plist>
PLIST
xcodebuild -exportArchive -archivePath "$ARCHIVE" -exportPath "$SORTIE/export" \
	-exportOptionsPlist "$SORTIE/export.plist" -allowProvisioningUpdates > "$SORTIE/export.log" 2>&1 \
	|| { tail -30 "$SORTIE/export.log" >&2; erreur "Xcode a refuse l'export. Journal : $SORTIE/export.log"; }
IPA="$(ls "$SORTIE/export"/*.ipa | head -1)"
[[ -f "$IPA" ]] || erreur "pas d'ipa apres l'export."

etape "Verification de la signature"
rm -rf "$SORTIE/verif"; mkdir -p "$SORTIE/verif"
( cd "$SORTIE/verif" && unzip -q "$IPA" )
APP_SIGNEE="$SORTIE/verif/Payload/$NOM_APP.app"
PROFIL="$(security cms -D -i "$APP_SIGNEE/embedded.mobileprovision" 2>/dev/null)"
profil() { echo "$PROFIL" | plutil -extract "$1" raw -; }
echo "$PROFIL" | grep -q "$IPAD_UDID" || erreur "l'iPad ($IPAD_UDID) n'est pas dans le profil : enregistre-le dans le compte Apple (developer.apple.com, Devices), puis relance."
[[ "$(profil TeamIdentifier.0)" == "$EQUIPE" ]] || erreur "le profil n'est pas celui de l'equipe $EQUIPE."
codesign --verify --deep --strict "$APP_SIGNEE" || erreur "signature invalide."
FIN_PROFIL="$(profil ExpirationDate)"
codesign -d --extract-certificates="$SORTIE/verif/cert" "$APP_SIGNEE" 2>/dev/null
FIN_CERTIFICAT="$(openssl x509 -inform der -in "$SORTIE/verif/cert0" -noout -enddate | cut -d= -f2)"
echo "Profil      : $(profil Name)"
echo "Fin profil  : $FIN_PROFIL"
echo "Fin certif. : $FIN_CERTIFICAT"

if [[ $ESSAI == 1 ]]; then
	echo; echo "Essai termine, rien n'a ete installe. Appli signee : $IPA"; exit 0
fi

etape "Installation sur l'iPad"
ios-deploy --id "$IPAD_UDID" --bundle "$APP_SIGNEE" || erreur "installation refusee. L'iPad est-il branche et deverrouille ?"

echo
echo "Installe. L'appli marchera jusqu'a la premiere de ces deux dates :"
echo "  profil     $FIN_PROFIL"
echo "  certificat $FIN_CERTIFICAT"
echo "Relance ce script avant, avec un compte Apple developpeur encore actif."
echo "Les donnees de l'appli sont gardees d'une installation a l'autre tant qu'on ne la supprime pas de l'iPad."
