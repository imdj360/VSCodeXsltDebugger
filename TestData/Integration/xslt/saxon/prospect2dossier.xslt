<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="3.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:xs="http://www.w3.org/2001/XMLSchema"
  xmlns:src="urn:src-functions"
  exclude-result-prefixes="xs src">

  <xsl:output method="xml" indent="yes" encoding="UTF-8" />
  <xsl:strip-space elements="*" />

  <!-- ═══════════════════════════════════════════════════════════
       Helper functions (native XPath 3.1 — no msxsl:script)
       ═══════════════════════════════════════════════════════════ -->

  <xsl:function name="src:cleanVat" as="xs:string">
    <xsl:param name="vat" as="xs:string" />
    <xsl:sequence select="replace(replace(replace($vat, 'BE ', ''), '\.', ''), ' ', '')" />
  </xsl:function>

  <xsl:function name="src:cleanMobile" as="xs:string">
    <xsl:param name="mobile" as="xs:string" />
    <xsl:sequence select="replace($mobile, ' ', '')" />
  </xsl:function>

  <xsl:function name="src:dateOnly" as="xs:string">
    <xsl:param name="iso" as="xs:string" />
    <xsl:sequence select="if (string-length($iso) ge 10) then substring($iso, 1, 10) else $iso" />
  </xsl:function>

  <xsl:function name="src:relationType" as="xs:string">
    <xsl:param name="linkType" as="xs:string" />
    <xsl:sequence
      select="
      if ($linkType = '4') then 'DIRECTOR'
      else if ($linkType = '6') then 'SHAREHOLDER'
      else if ($linkType = '1') then 'CONTACT'
      else if ($linkType = '2') then 'PARTNER'
      else 'RELATED'
    " />
  </xsl:function>

  <xsl:function name="src:gender" as="xs:string">
    <xsl:param name="g" as="xs:string" />
    <xsl:sequence
      select="
      if ($g = 'M') then 'MALE'
      else if ($g = 'F') then 'FEMALE'
      else $g
    " />
  </xsl:function>

  <!-- ═══════════════════════════════════════════════════════════
       Root
       ═══════════════════════════════════════════════════════════ -->
  <xsl:template match="/">
    <xsl:apply-templates select="CrmData" />
  </xsl:template>

  <xsl:template match="CrmData">
    <xsl:variable name="prospect" select="ProspectInfo" />
    <!-- WHY: deduplicate AssociatedPartiesInfo by id — source can return the same party
         multiple times when a party has multiple linkTypes (e.g. DIRECTOR + SHAREHOLDER) -->
    <xsl:variable name="associatedParties"
      select="AssociatedPartiesInfo[not(id = preceding-sibling::AssociatedPartiesInfo/id)]" />

    <root>
      <frontOffice>
        <identifier>FRONT_OFFICE</identifier>
      </frontOffice>

      <dossier>
        <externalIdentifier>
          <xsl:value-of select="$prospect/id" />
        </externalIdentifier>
        <name>
          <xsl:value-of select="$prospect/displayName" />
        </name>
        <type>KNOW_YOUR_CUSTOMER</type>
        <service>KNOW_YOUR_CUSTOMER</service>
        <client>
          <externalIdentifier>
            <xsl:value-of select="$prospect/id" />
          </externalIdentifier>
        </client>
        <externalInfo>
          <source>SourceSystem</source>
          <metadata>
            <SRC_UNIQUE_ID>
              <xsl:value-of select="$prospect/uniqueIdentifier" />
            </SRC_UNIQUE_ID>
            <SRC_CRM_TYPE>
              <xsl:value-of select="$prospect/crmType" />
            </SRC_CRM_TYPE>
            <SRC_TYPE>
              <xsl:value-of select="$prospect/type" />
            </SRC_TYPE>
            <xsl:if test="$prospect/associate != ''">
              <SRC_ASSOCIATE>
                <xsl:value-of select="$prospect/associate" />
              </SRC_ASSOCIATE>
            </xsl:if>
            <xsl:if test="$prospect/associateEmail != ''">
              <SRC_ASSOCIATE_EMAIL>
                <xsl:value-of select="$prospect/associateEmail" />
              </SRC_ASSOCIATE_EMAIL>
            </xsl:if>
            <xsl:if test="$prospect/totalRisk != ''">
              <METADATA_RISK>
                <xsl:value-of select="$prospect/totalRisk" />
              </METADATA_RISK>
            </xsl:if>
          </metadata>
        </externalInfo>

        <!-- relatedParties on dossier — deduplicated by party id -->
        <xsl:if test="$associatedParties">
          <relatedParties>
            <xsl:for-each select="$associatedParties">
              <xsl:variable name="partyUID" select="uniqueIdentifier" />
              <xsl:variable name="matchedFrom"
                select="$prospect/froms[uniqueIdentifier = $partyUID]" />
              <xsl:variable name="linkType"
                select="if ($matchedFrom) then string($matchedFrom[1]/linkType) else ''" />
              <party>
                <identifier>
                  <externalIdentifier>
                    <xsl:value-of select="id" />
                  </externalIdentifier>
                </identifier>
                <relationType>
                  <xsl:value-of select="src:relationType($linkType)" />
                </relationType>
              </party>
            </xsl:for-each>
          </relatedParties>
        </xsl:if>
      </dossier>

      <!-- ═══════════════════════════════════════════════════════
           associatedParties array
           First entry: the prospect itself
           Remaining entries: each deduplicated party
           ═══════════════════════════════════════════════════════ -->
      <associatedParties>

        <!-- ── Prospect as first associated party ── -->
        <associatedParty>
          <externalIdentifier>
            <xsl:value-of select="$prospect/id" />
          </externalIdentifier>

          <xsl:choose>
            <!-- Company (type == 0) -->
            <xsl:when test="$prospect/type = '0'">
              <company>
                <name>
                  <xsl:value-of select="$prospect/name" />
                </name>
                <xsl:if test="$prospect/vatNumber != '' and $prospect/vatNumber != 'VatPending'">
                  <vatNumber>
                    <xsl:value-of select="src:cleanVat(string($prospect/vatNumber))" />
                  </vatNumber>
                  <vatLiable>true</vatLiable>
                </xsl:if>
                <xsl:if test="$prospect/businessNumber != ''">
                  <companyNumber>
                    <xsl:value-of select="$prospect/businessNumber" />
                  </companyNumber>
                </xsl:if>
                <xsl:if test="$prospect/legalForm != ''">
                  <companyType>
                    <xsl:value-of select="$prospect/legalForm" />
                  </companyType>
                </xsl:if>
                <xsl:if test="$prospect/email != ''">
                  <email>
                    <xsl:value-of select="$prospect/email" />
                  </email>
                </xsl:if>
                <xsl:if test="$prospect/phone != ''">
                  <phone>
                    <xsl:value-of select="$prospect/phone" />
                  </phone>
                </xsl:if>
                <xsl:if test="$prospect/website != ''">
                  <website>
                    <xsl:value-of select="$prospect/website" />
                  </website>
                </xsl:if>
                <xsl:call-template name="address">
                  <xsl:with-param name="street" select="$prospect/addressStreet" />
                  <xsl:with-param name="number" select="$prospect/addressNumber" />
                  <xsl:with-param name="zip" select="$prospect/addressZipCode" />
                  <xsl:with-param name="city" select="$prospect/addressCity" />
                  <xsl:with-param name="country" select="$prospect/addressCountryCode" />
                  <xsl:with-param name="countryFallback" select="$prospect/country" />
                </xsl:call-template>
                <owners />
              </company>
              <!-- WHY: only include froms matched in AssociatedPartiesInfo — target system rejects
              unresolvable references -->
              <!-- WHY: use matched party id (UUID) — associatedParties are keyed by id, not
              uniqueIdentifier -->
              <!-- WHY: deduplicate by matched party id — same party can appear multiple times in
              froms[] -->
              <xsl:variable name="resolvedFroms"
                select="$prospect/froms[uniqueIdentifier = $associatedParties/uniqueIdentifier]" />
              <xsl:if test="$resolvedFroms">
                <relatedParties>
                  <xsl:for-each-group select="$resolvedFroms"
                    group-by="$associatedParties[uniqueIdentifier = current()/uniqueIdentifier]/id">
                    <xsl:variable name="matchedPartyId" select="current-grouping-key()" />
                    <xsl:variable name="linkType" select="string(current-group()[1]/linkType)" />
                    <party>
                      <identifier>
                        <externalIdentifier>
                          <xsl:value-of select="$matchedPartyId" />
                        </externalIdentifier>
                      </identifier>
                      <relationType>
                        <xsl:value-of select="src:relationType($linkType)" />
                      </relationType>
                    </party>
                  </xsl:for-each-group>
                </relatedParties>
              </xsl:if>
            </xsl:when>

            <!-- Individual (type != 0) -->
            <xsl:otherwise>
              <individual>
                <lastName>
                  <xsl:value-of select="$prospect/name" />
                </lastName>
                <xsl:if test="$prospect/firstName != ''">
                  <firstName>
                    <xsl:value-of select="$prospect/firstName" />
                  </firstName>
                </xsl:if>
                <xsl:if test="$prospect/birthDate != ''">
                  <dateOfBirth>
                    <xsl:value-of select="src:dateOnly(string($prospect/birthDate))" />
                  </dateOfBirth>
                </xsl:if>
                <xsl:if test="$prospect/gender != ''">
                  <gender>
                    <xsl:value-of select="src:gender(string($prospect/gender))" />
                  </gender>
                </xsl:if>
                <xsl:if test="$prospect/nationalityCountryCode != ''">
                  <nationality>
                    <xsl:value-of select="$prospect/nationalityCountryCode" />
                  </nationality>
                </xsl:if>
                <xsl:if test="$prospect/languageCode != ''">
                  <language>
                    <xsl:value-of select="upper-case($prospect/languageCode)" />
                  </language>
                </xsl:if>
                <xsl:variable name="mobile" select="src:cleanMobile(string($prospect/mobile))" />
                <xsl:if test="$mobile != ''">
                  <mobilePhone>
                    <xsl:value-of select="$mobile" />
                  </mobilePhone>
                </xsl:if>
                <xsl:if test="$prospect/email != ''">
                  <email>
                    <xsl:value-of select="$prospect/email" />
                  </email>
                </xsl:if>
                <xsl:if test="$prospect/nationalIdNumber != ''">
                  <nationalRegistrationNumber>
                    <xsl:value-of select="$prospect/nationalIdNumber" />
                  </nationalRegistrationNumber>
                </xsl:if>
                <xsl:if test="$prospect/idCardNumber != ''">
                  <identityCardNumber>
                    <xsl:value-of select="$prospect/idCardNumber" />
                  </identityCardNumber>
                </xsl:if>
                <xsl:if test="$prospect/idCardNumberExpiryDate != ''">
                  <identityCardValidTo>
                    <xsl:value-of select="src:dateOnly(string($prospect/idCardNumberExpiryDate))" />
                  </identityCardValidTo>
                </xsl:if>
                <xsl:if test="$prospect/bankIBAN != ''">
                  <iban>
                    <xsl:value-of select="$prospect/bankIBAN" />
                  </iban>
                </xsl:if>
                <xsl:call-template name="address">
                  <xsl:with-param name="street" select="$prospect/addressStreet" />
                  <xsl:with-param name="number" select="$prospect/addressNumber" />
                  <xsl:with-param name="zip" select="$prospect/addressZipCode" />
                  <xsl:with-param name="city" select="$prospect/addressCity" />
                  <xsl:with-param name="country" select="$prospect/addressCountryCode" />
                  <xsl:with-param name="countryFallback" select="$prospect/country" />
                </xsl:call-template>
              </individual>
            </xsl:otherwise>
          </xsl:choose>

          <externalInfo>
            <source>SourceSystem</source>
            <metadata>
              <SRC_ID>
                <xsl:value-of select="$prospect/id" />
              </SRC_ID>
              <SRC_UNIQUE_ID>
                <xsl:value-of select="$prospect/uniqueIdentifier" />
              </SRC_UNIQUE_ID>
              <SRC_CRM_TYPE>
                <xsl:value-of select="$prospect/crmType" />
              </SRC_CRM_TYPE>
              <SRC_LAST_SYNC_DATE>
                <xsl:value-of select="$prospect/lastSyncDate" />
              </SRC_LAST_SYNC_DATE>
              <xsl:if test="$prospect/tags/tag">
                <SRC_TAGS>
                  <xsl:value-of select="string-join($prospect/tags/tag, ',')" />
                </SRC_TAGS>
              </xsl:if>
              <xsl:if test="$prospect/remark != ''">
                <SRC_REMARK>
                  <xsl:value-of select="$prospect/remark" />
                </SRC_REMARK>
              </xsl:if>
              <xsl:if test="$prospect/legalForm != ''">
                <SRC_LEGAL_FORM>
                  <xsl:value-of select="$prospect/legalForm" />
                </SRC_LEGAL_FORM>
              </xsl:if>
              <xsl:if test="$prospect/assistant != ''">
                <SRC_ASSISTANT>
                  <xsl:value-of select="$prospect/assistant" />
                </SRC_ASSISTANT>
              </xsl:if>
              <xsl:if test="$prospect/assistantEmail != ''">
                <SRC_ASSISTANT_EMAIL>
                  <xsl:value-of select="$prospect/assistantEmail" />
                </SRC_ASSISTANT_EMAIL>
              </xsl:if>
              <xsl:if test="$prospect/responsible != ''">
                <SRC_RESPONSIBLE>
                  <xsl:value-of select="$prospect/responsible" />
                </SRC_RESPONSIBLE>
              </xsl:if>
              <xsl:if test="$prospect/responsibleEmail != ''">
                <SRC_RESPONSIBLE_EMAIL>
                  <xsl:value-of select="$prospect/responsibleEmail" />
                </SRC_RESPONSIBLE_EMAIL>
              </xsl:if>
            </metadata>
          </externalInfo>
        </associatedParty>

        <!-- ── Each deduplicated associated party ── -->
        <xsl:for-each select="$associatedParties">
          <xsl:variable name="partyUID" select="uniqueIdentifier" />
          <xsl:variable name="matchedFrom" select="$prospect/froms[uniqueIdentifier = $partyUID]" />
          <xsl:variable name="linkType"
            select="if ($matchedFrom) then string($matchedFrom[1]/linkType) else ''" />

          <associatedParty>
            <externalIdentifier>
              <xsl:value-of select="id" />
            </externalIdentifier>

            <xsl:choose>
              <!-- Person -->
              <xsl:when test="isPerson = 'true'">
                <individual>
                  <lastName>
                    <xsl:value-of select="name" />
                  </lastName>
                  <xsl:if test="firstName != ''">
                    <firstName>
                      <xsl:value-of select="firstName" />
                    </firstName>
                  </xsl:if>
                  <xsl:if test="birthDate != ''">
                    <dateOfBirth>
                      <xsl:value-of select="src:dateOnly(string(birthDate))" />
                    </dateOfBirth>
                  </xsl:if>
                  <xsl:if test="gender != ''">
                    <gender>
                      <xsl:value-of select="src:gender(string(gender))" />
                    </gender>
                  </xsl:if>
                  <xsl:if test="nationalityCountryCode != ''">
                    <nationality>
                      <xsl:value-of select="nationalityCountryCode" />
                    </nationality>
                  </xsl:if>
                  <xsl:if test="languageCode != ''">
                    <language>
                      <xsl:value-of select="upper-case(languageCode)" />
                    </language>
                  </xsl:if>
                  <xsl:variable name="partyMobile" select="src:cleanMobile(string(mobile))" />
                  <xsl:if test="$partyMobile != ''">
                    <mobilePhone>
                      <xsl:value-of select="$partyMobile" />
                    </mobilePhone>
                  </xsl:if>
                  <xsl:if test="email != ''">
                    <email>
                      <xsl:value-of select="email" />
                    </email>
                  </xsl:if>
                  <xsl:if test="nationalIdNumber != ''">
                    <nationalRegistrationNumber>
                      <xsl:value-of select="nationalIdNumber" />
                    </nationalRegistrationNumber>
                  </xsl:if>
                  <xsl:if test="idCardNumber != ''">
                    <identityCardNumber>
                      <xsl:value-of select="idCardNumber" />
                    </identityCardNumber>
                  </xsl:if>
                  <xsl:if test="idCardNumberExpiryDate != ''">
                    <identityCardValidTo>
                      <xsl:value-of select="src:dateOnly(string(idCardNumberExpiryDate))" />
                    </identityCardValidTo>
                  </xsl:if>
                  <xsl:if test="bankIBAN != ''">
                    <iban>
                      <xsl:value-of select="bankIBAN" />
                    </iban>
                  </xsl:if>
                  <xsl:call-template name="address">
                    <xsl:with-param name="street" select="addressStreet" />
                    <xsl:with-param name="number" select="addressNumber" />
                    <xsl:with-param name="zip" select="addressZipCode" />
                    <xsl:with-param name="city" select="addressCity" />
                    <xsl:with-param name="country" select="addressCountryCode" />
                    <xsl:with-param name="countryFallback" select="country" />
                  </xsl:call-template>
                </individual>
              </xsl:when>

              <!-- Company -->
              <xsl:otherwise>
                <company>
                  <name>
                    <xsl:value-of select="name" />
                  </name>
                  <xsl:if test="vatNumber != '' and vatNumber != 'VatPending'">
                    <vatNumber>
                      <xsl:value-of select="src:cleanVat(string(vatNumber))" />
                    </vatNumber>
                    <vatLiable>true</vatLiable>
                  </xsl:if>
                  <xsl:if test="businessNumber != ''">
                    <companyNumber>
                      <xsl:value-of select="businessNumber" />
                    </companyNumber>
                  </xsl:if>
                  <xsl:call-template name="address">
                    <xsl:with-param name="street" select="addressStreet" />
                    <xsl:with-param name="number" select="addressNumber" />
                    <xsl:with-param name="zip" select="addressZipCode" />
                    <xsl:with-param name="city" select="addressCity" />
                    <xsl:with-param name="country" select="addressCountryCode" />
                    <xsl:with-param name="countryFallback" select="country" />
                  </xsl:call-template>
                </company>
              </xsl:otherwise>
            </xsl:choose>

            <externalInfo>
              <source>SourceSystem</source>
              <metadata>
                <SRC_ID>
                  <xsl:value-of select="id" />
                </SRC_ID>
                <SRC_UNIQUE_ID>
                  <xsl:value-of select="uniqueIdentifier" />
                </SRC_UNIQUE_ID>
                <xsl:if test="$linkType != ''">
                  <SRC_LINK_TYPE>
                    <xsl:value-of select="$linkType" />
                  </SRC_LINK_TYPE>
                </xsl:if>
                <!-- SRC_RELATION_TYPE: unmatched linkType falls back to RELATED per spec -->
                <SRC_RELATION_TYPE>
                  <xsl:value-of select="src:relationType($linkType)" />
                </SRC_RELATION_TYPE>
              </metadata>
            </externalInfo>
          </associatedParty>
        </xsl:for-each>

      </associatedParties>
    </root>
  </xsl:template>

  <!-- ═══════════════════════════════════════════════════════════
       Named template: address block
       Only emits <address> when country is present
       ═══════════════════════════════════════════════════════════ -->
  <xsl:template name="address">
    <xsl:param name="street" />
    <xsl:param name="number" />
    <xsl:param name="zip" />
    <xsl:param name="city" />
    <xsl:param name="country" />
    <xsl:param name="countryFallback" select="''" />
    <xsl:variable name="s"  select="string($street)"/>
    <xsl:variable name="n"  select="string($number)"/>
    <xsl:variable name="z"  select="string($zip)"/>
    <xsl:variable name="ct" select="string($city)"/>
    <xsl:variable name="c"  select="string($country)"/>
    <xsl:variable name="cf" select="string($countryFallback)"/>
    <xsl:variable name="resolvedCountry"
      select="if ($c != '') then upper-case($c) else if ($cf != '') then upper-case($cf) else ''" />
    <xsl:if test="$resolvedCountry != ''">
      <address>
        <country>
          <xsl:value-of select="$resolvedCountry" />
        </country>
        <xsl:if test="$s != ''">
          <fullStreet>
            <xsl:value-of select="$s" />
            <xsl:if test="$n != ''">
              <xsl:text> </xsl:text>
              <xsl:value-of select="$n" />
            </xsl:if>
          </fullStreet>
        </xsl:if>
        <xsl:if test="$z != ''">
          <postalCode>
            <xsl:value-of select="$z" />
          </postalCode>
        </xsl:if>
        <xsl:if test="$ct != ''">
          <city>
            <xsl:value-of select="$ct" />
          </city>
        </xsl:if>
      </address>
    </xsl:if>
  </xsl:template>

</xsl:stylesheet>